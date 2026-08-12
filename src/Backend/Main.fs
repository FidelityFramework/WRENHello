/// WREN Stack demo application — native backend.
///
/// Architecture:
///   1. Native Clef backend (this code, compiled by Composer)
///   2. GTK3 window hosting a WebKitGTK WebView (Farscape-generated bindings)
///   3. UI is the Fable/Partas.Solid bundle embedded via EmbeddedAssets.fs
///   4. Bridge: WebKit script messages carrying the shared typed protocol
///      - UI -> native: script-message-received::wren (handler below)
///      - native -> UI: webkit_web_view_run_javascript -> window.wrenDispatch
///      (WebSocket + BAREWire replaces this channel when those land natively;
///       the protocol types in Shared/Protocol.fs stay unchanged.)
///
/// State crossing the C callback boundary lives in a malloc'd slot buffer
/// passed as the signal's user_data (the HelloWayland pattern) — no Clef
/// mutable globals cross the FFI:
///   nativeint view: slot 0 = WebKitWebView*, slot 1 = GtkWindow*
///   int64 view:     slot 2 = the running counter total
module WrenHello.Backend.Main

open Console
open Fidelity.Gtk3.Init.Api
open Fidelity.Gtk3.Window.Api
open Fidelity.Gtk3.Container.Api
open Fidelity.Gtk3.Widget.Api
open Fidelity.Gtk3.Main.Api
// NOTE: Fidelity.Libc.DynamicLink is used fully qualified (like Memory
// below) rather than opened: its generated child module DynamicLink.Api
// fails type-checking ('describe' unresolved — a Farscape generation bug
// in every Libc *Api file), and `open`ing the raw module pulls the broken
// child into reachability, while qualified calls leave it unreachable.
open WrenHello.Shared.Protocol
open WrenHello.Backend

// ── App-local extern patches (the HelloWayland pattern) ──────────────────
// Two reasons these exist, both documented in docs/composer-findings.md:
// 1. Some generated signatures carry types the native lowering cannot
//    resolve yet (GConnectFlags, GtkWindowType, gint/gboolean aliases,
//    GAsyncReadyCallback). C passes all of them as ints/pointers, so
//    scalar-typed local declarations are ABI-identical.
// 2. Extern library ATTRIBUTE names become -l flags verbatim, and the
//    Farscape attribute "webkit2gtk" does not match the actual soname
//    libwebkit2gtk-4.1.so — so every webkit call is declared here with
//    the real library name (jsc_* live in javascriptcoregtk-4.1).
// This also drops the gobject and webkit binding projects from the
// dependency set entirely.

[<FidelityExtern("gtk-3", "gtk_window_new")>]
let private gtkWindowNew (windowType: int) : option<nativeint> =
    NativeDefault.zeroed ()

[<FidelityExtern("gtk-3", "gtk_window_set_default_size")>]
let private gtkWindowSetDefaultSize (window: option<nativeint>) (width: int) (height: int) : unit =
    NativeDefault.zeroed ()

[<FidelityExtern("gobject-2.0", "g_signal_connect_data")>]
let private gSignalConnectData (instance: nativeint) (detailedSignal: option<nativeptr<byte>>)
                               (cHandler: nativeint) (data: nativeint)
                               (destroyData: nativeint) (connectFlags: int) : uint64 =
    NativeDefault.zeroed ()

[<FidelityExtern("webkit2gtk-4.1", "webkit_user_content_manager_new")>]
let private webkitUcmNew () : option<nativeint> =
    NativeDefault.zeroed ()

[<FidelityExtern("webkit2gtk-4.1", "webkit_web_view_new_with_user_content_manager")>]
let private webkitWebViewNewWithUcm (ucm: option<nativeint>) : option<nativeint> =
    NativeDefault.zeroed ()

[<FidelityExtern("webkit2gtk-4.1", "webkit_web_view_get_settings")>]
let private webkitGetSettings (webView: option<nativeint>) : option<nativeint> =
    NativeDefault.zeroed ()

[<FidelityExtern("webkit2gtk-4.1", "webkit_settings_set_enable_developer_extras")>]
let private webkitSetEnableDeveloperExtras (settings: option<nativeint>) (enabled: int) : unit =
    NativeDefault.zeroed ()

[<FidelityExtern("webkit2gtk-4.1", "webkit_user_content_manager_register_script_message_handler")>]
let private webkitRegisterScriptMessageHandler (manager: option<nativeint>)
                                               (name: option<nativeptr<byte>>) : int =
    NativeDefault.zeroed ()

[<FidelityExtern("webkit2gtk-4.1", "webkit_web_view_load_html")>]
let private webkitLoadHtml (webView: option<nativeint>) (content: option<nativeptr<byte>>)
                           (baseUri: option<nativeptr<byte>>) : unit =
    NativeDefault.zeroed ()

// evaluate_javascript (not run_javascript): it takes an EXPLICIT length,
// which matters — Clef memref strings are length-carried, not reliably
// NUL-terminated, and run_javascript reading to NUL intermittently picked
// up trailing garbage (SyntaxError in the page, lost events).
[<FidelityExtern("webkit2gtk-4.1", "webkit_web_view_evaluate_javascript")>]
let private webkitEvaluateJavascript (webView: option<nativeint>) (script: option<nativeptr<byte>>)
                                     (length: int64) (worldName: option<nativeptr<byte>>)
                                     (sourceUri: option<nativeptr<byte>>)
                                     (cancellable: option<nativeint>) (callback: nativeint)
                                     (userData: nativeint) : unit =
    NativeDefault.zeroed ()

[<FidelityExtern("webkit2gtk-4.1", "webkit_javascript_result_get_js_value")>]
let private webkitJsResultGetJsValue (jsResult: option<nativeint>) : option<nativeint> =
    NativeDefault.zeroed ()

[<FidelityExtern("javascriptcoregtk-4.1", "jsc_value_to_string")>]
let private jscValueToString (value: option<nativeint>) : option<nativeint> =
    NativeDefault.zeroed ()

/// Push an event into the WebView: build "window.wrenDispatch('<payload>')"
/// and hand it to the page fire-and-forget. run_javascript is async on the
/// GTK main loop, so this never blocks the handler.
let pushEvent (webview: nativeint) (ev: Event) : unit =
    let payload = Codec.encodeEvent ev
    // Echo the native side of the hop to stdout (launch from a terminal
    // to watch this half of the conversation; the UI half logs to the
    // WebView inspector console).
    Console.writeln (String.concat2 "wren → UI: " payload)
    let js = String.concat2 (String.concat2 "window.wrenDispatch('" payload) "')"
    webkitEvaluateJavascript (Some webview) (Some js.Pointer)
        (int64 (String.length js)) None None None 0n 0n

/// Handler for script-message-received::wren.
/// C signature: void (*)(WebKitUserContentManager*, WebKitJavascriptResult*, gpointer).
/// Resolved at runtime via dlsym as "WrenHello.Backend.Main.onWrenMessage"
/// and connected with g_signal_connect_data; user_data is the state buffer.
let onWrenMessage (manager: nativeint) (jsResult: nativeint) (userData: nativeint) : unit =
    match jscValueToString (webkitJsResultGetJsValue (Some jsResult)) with
    | None -> ()
    | Some payload ->
        Console.writeln "wren ← UI: command received"
        let handles = NativePtr.ofNativeInt<nativeint> userData
        let counter = NativePtr.ofNativeInt<int64> userData
        let webview = NativePtr.get handles 0
        let window = NativePtr.get handles 1
        // Single-level matches only: nested patterns like Some (Adjust d)
        // are outside Composer's supported pattern surface today.
        match Codec.decodeCommand payload with
        | None -> ()
        | Some cmd ->
            match cmd with
            | Adjust delta ->
                // The sum lives HERE, in the native binary. Deltas may be negative.
                let total = NativePtr.get counter 2 + int64 delta
                NativePtr.set counter 2 total
                pushEvent webview (CounterChanged (int total))
            | Reset ->
                NativePtr.set counter 2 0L
                pushEvent webview (CounterChanged 0)
            | Close -> gtk_main_quit ()
            | Maximize ->
                gtk_window_maximize (Some window)
                pushEvent webview Acknowledged
            | Restore ->
                gtk_window_unmaximize (Some window)
                pushEvent webview Acknowledged

[<EntryPoint>]
let main _ =
    gtk_init None None

    match gtkWindowNew 0 with
    | None ->
        Console.writeln "WrenHello: failed to create GTK window"
        1
    | Some window ->

    match webkitUcmNew () with
    | None ->
        Console.writeln "WrenHello: failed to create user content manager"
        1
    | Some ucm ->

    match webkitWebViewNewWithUcm (Some ucm) with
    | None ->
        Console.writeln "WrenHello: failed to create WebView"
        1
    | Some webview ->

    match Fidelity.Libc.Memory.malloc (unativeint 24) with
    | None ->
        Console.writeln "WrenHello: failed to allocate state"
        1
    | Some state ->

    gtk_window_set_title (Some window) (Some "WREN Hello".Pointer)
    gtkWindowSetDefaultSize (Some window) 1024 768

    // Enable the inspector (right-click -> Inspect Element) for demos
    let settings = webkitGetSettings (Some webview)
    webkitSetEnableDeveloperExtras settings 1

    // State slots shared with the signal handler
    let handles = NativePtr.ofNativeInt<nativeint> state
    let counter = NativePtr.ofNativeInt<int64> state
    NativePtr.set handles 0 webview
    NativePtr.set handles 1 window
    NativePtr.set counter 2 0L

    // UI -> native channel: register the "wren" handler, then connect the
    // signal to our exported Clef function (dlsym by dotted symbol name —
    // the same pattern HelloWayland uses for its Wayland listeners).
    webkitRegisterScriptMessageHandler (Some ucm) (Some "wren".Pointer) |> ignore
    match Fidelity.Libc.DynamicLink.dlsym (Some 0n) (Some "WrenHello.Backend.Main.onWrenMessage".Pointer) with
    | Some handler ->
        gSignalConnectData ucm (Some "script-message-received::wren".Pointer)
            handler state 0n 0 |> ignore
    | None ->
        Console.writeln "WrenHello: could not resolve message handler symbol"

    // Close the app when the window is destroyed
    match Fidelity.Libc.DynamicLink.dlsym (Some 0n) (Some "gtk_main_quit".Pointer) with
    | Some quitHandler ->
        gSignalConnectData window (Some "destroy".Pointer)
            quitHandler 0n 0n 0 |> ignore
    | None -> ()

    // The weld: the complete Fable/Vite UI bundle, straight from .rodata
    gtk_container_add (Some window) (Some webview)
    let html = EmbeddedAssets.IndexHtml
    webkitLoadHtml (Some webview) (Some html.Pointer) None

    gtk_widget_show_all (Some window)
    gtk_main ()

    Fidelity.Libc.Memory.free (Some state)
    0
