namespace WrenHello.Backend

open Fidelity.Platform

/// WREN Stack Demo Application
///
/// Architecture:
/// 1. Native F# backend (this code, compiled via Firefly)
/// 2. GTK window with WebKitGTK widget (dynamically loaded)
/// 3. Frontend loads in the WebView
/// 4. Communication via WebSocket + BAREWire (future)
module Main =

    [<EntryPoint>]
    let main _ =
        // Initialize GTK
        WebView.initGTK ()

        // Create WebView window
        let wv = WebView.create "WREN Hello World" 1024 768

        // Load initial HTML content
        // In the full WREN stack, this would:
        // 1. Load the Partas.Solid compiled frontend
        // 2. Frontend connects to WebSocket server
        // 3. BAREWire handles typed communication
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
            <div>Backend: F# → Firefly → Native Binary</div>
            <div>Bridge: WebSocket + BAREWire</div>
        </div>
    </div>
</body>
</html>
"""

        WebView.loadHtml wv html

        // Run GTK main loop (blocks until window closes)
        WebView.run wv

        0

