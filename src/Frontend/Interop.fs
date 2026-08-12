/// The JavaScript ends of the bridge. Two one-liners — everything else that
/// crosses the boundary goes through the shared protocol and the codecs.
module WrenHello.Frontend.Interop

open Fable.Core

/// UI -> native: post a payload to the script-message handler the backend
/// registered under the name "wren".
[<Emit("window.webkit.messageHandlers.wren.postMessage($0)")>]
let postMessage (payload: string) : unit = jsNative

/// native -> UI: install the function the backend invokes via
/// webkit_web_view_run_javascript("window.wrenDispatch('...')").
[<Emit("window.wrenDispatch = $0")>]
let setDispatch (handler: string -> unit) : unit = jsNative

/// Frontend-local state (no bridge involved): swap the DaisyUI theme.
/// data-theme on <html> is the single authority, persisted in
/// localStorage('theme') — the braidpoint-site pattern.
[<Emit("document.documentElement.setAttribute('data-theme', $0)")>]
let setTheme (name: string) : unit = jsNative

[<Emit("(function(){try{return localStorage.getItem('theme')||''}catch(e){return ''}})()")>]
let getSavedTheme () : string = jsNative

[<Emit("(function(){try{localStorage.setItem('theme', $0)}catch(e){}})()")>]
let saveTheme (name: string) : unit = jsNative

/// Bridge hop tracing, visible in the WebView inspector's Console tab.
[<Emit("console.log($0)")>]
let consoleLog (line: string) : unit = jsNative
