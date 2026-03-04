namespace WrenHello.Backend

open Fidelity.Gtk3.Init.Api
open Fidelity.Gtk3.Window.Api
open Fidelity.Gtk3.Container.Api
open Fidelity.Gtk3.Widget.Api
open Fidelity.Gtk3.Main.Api
open Fidelity.Webkit2gtk.Web.Api
open Fidelity.Webkit2gtk.Settings.Api
open Fidelity.Gobject.Core.Api
open Fidelity.Libc.DynamicLink.Api

/// WREN Stack Demo Application
///
/// Architecture:
/// 1. Native Clef backend (this code, compiled via Composer)
/// 2. GTK window with WebKitGTK widget (Farscape-generated bindings)
/// 3. Frontend loads in the WebView
/// 4. Communication via WebSocket + BAREWire (future)
module Main =

    [<EntryPoint>]
    let main _ =
        // Initialize GTK
        gtk_init None None

        // Create GTK window (GTK_WINDOW_TOPLEVEL = 0)
        let window = gtk_window_new (int32 0)
        gtk_window_set_title window "WREN Hello World".Pointer
        gtk_window_set_default_size window (int32 1024) (int32 768)

        // Create WebKit widget
        let webview = webkit_web_view_new ()

        // Enable developer tools
        let settings = webkit_web_view_get_settings webview
        webkit_settings_set_enable_developer_extras settings (int32 1)

        // Add WebView to window
        gtk_container_add window webview

        // Connect "destroy" signal → gtk_main_quit so closing the window exits the app
        let quitHandler = dlsym None "gtk_main_quit".Pointer
        match quitHandler with
        | Ok handler ->
            g_signal_connect_data window "destroy".Pointer handler 0n 0n (int32 0) |> ignore
        | Error _ -> ()

        // Load HTML content
        let html = """
<!DOCTYPE html>
<html>
<head>
    <meta charset="utf-8">
    <title>WREN Hello</title>
    <style>
        body {
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
            display: flex;
            justify-content: center;
            align-items: center;
            height: 100vh;
            margin: 0;
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            color: white;
        }
        .container {
            text-align: center;
        }
        h1 { font-size: 3em; margin-bottom: 0.5em; }
        p { font-size: 1.2em; opacity: 0.9; }
        .stack {
            font-family: monospace;
            background: rgba(255,255,255,0.2);
            padding: 1em;
            border-radius: 8px;
            margin-top: 2em;
        }
    </style>
</head>
<body>
    <div class="container">
        <h1>WREN Stack</h1>
        <p>WebView + Reactive + Embedded + Native</p>
        <div class="stack">
            <div>Frontend: Partas.Solid → JavaScript</div>
            <div>Backend: Clef → Composer → Native Binary</div>
            <div>Bridge: WebSocket + BAREWire</div>
        </div>
    </div>
</body>
</html>
"""

        webkit_web_view_load_html webview html.Pointer None

        // Show window and run GTK main loop (blocks until window closes)
        gtk_widget_show_all window
        gtk_main ()

        0
