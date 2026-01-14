# WREN Hello

A sample application demonstrating the **WREN Stack** - a lightweight desktop application architecture that fuses web UI technologies with native F# code.

## What is the WREN Stack?

**W**ebView + **R**eactive + **E**mbedded + **N**ative

The WREN Stack eliminates the bloat of Electron by using the operating system's native WebView (WebKitGTK on Linux, WebView2 on Windows, WKWebView on macOS) as a rendering surface while running application logic as native code compiled by Firefly.

| Aspect | Electron | WREN Stack |
|--------|----------|------------|
| Binary Size | 150-300 MB | 2-10 MB |
| Memory Usage | 100-200 MB | 10-30 MB |
| Cold Start | 2-5 seconds | 50-200 ms |
| Browser Engine | Bundled Chromium | System WebView |

## Architecture

```
┌─────────────────────────────────────────────┐
│           WREN Stack Application            │
├─────────────────────────────────────────────┤
│  Frontend (Face)     │  Backend (Brain)     │
│  ─────────────────   │  ──────────────────  │
│  Partas.Solid        │  F# Native Code      │
│  Fable → JavaScript  │  Firefly → LLVM      │
│  DaisyUI + Tailwind  │  Direct syscalls     │
├─────────────────────────────────────────────┤
│        BAREWire over localhost WebSocket    │
└─────────────────────────────────────────────┘
```

## Project Structure

```
WrenHello/
├── src/
│   ├── Shared/
│   │   └── Protocol.fs      # Shared types (compiled by both Fable & Firefly)
│   ├── Frontend/
│   │   └── App.fs           # Partas.Solid UI components
│   └── Backend/
│       └── Main.fs          # Native F# application entry point
├── index.html               # Vite entry point
├── vite.config.js           # Vite bundler configuration
├── tailwind.config.js       # Tailwind CSS configuration
└── package.json             # Node dependencies for frontend build
```

## Key Components

### Shared Protocol (`src/Shared/Protocol.fs`)

Defines message types that are compiled by both Fable (for the frontend) and Firefly (for the native backend). BAREWire ensures binary compatibility between the two representations.

```fsharp
type WindowAction =
    | Close
    | Maximize
    | Restore
```

### Frontend (`src/Frontend/App.fs`)

Uses Partas.Solid (F# bindings for SolidJS) with DaisyUI components. The UI sends typed commands to the native backend via BAREWire over WebSocket.

### Backend (`src/Backend/Main.fs`)

Native F# code compiled by Firefly that creates a GTK window with a WebKitGTK WebView and handles commands from the frontend.

## Prerequisites

- [.NET SDK](https://dotnet.microsoft.com/download) (for Fable compilation)
- [Node.js](https://nodejs.org/) (for Vite and frontend dependencies)
- [Firefly](https://github.com/speakez-llc/Firefly) (for native F# compilation)
- GTK4 and WebKitGTK (on Linux)

## Building

### Frontend (JavaScript bundle)

```bash
npm install
npm run build
```

This runs Fable to compile F# to JavaScript, then Vite to bundle everything.

### Full Application

The complete WREN Stack build process ("The Weld") is handled by Firefly:

1. Fable compiles `src/Frontend/*.fs` → JavaScript
2. Vite bundles JS + CSS → `index.html`
3. Firefly embeds `index.html` into the native binary's `.rodata` section
4. Firefly compiles `src/Backend/*.fs` → MLIR → LLVM → native binary

## How It Works

1. **Startup**: The native binary spawns a WebSocket server on localhost and creates a system WebView window
2. **UI Loading**: The embedded HTML (with all assets inlined) is passed directly to `WebView.setHtml()` - no file fetches needed
3. **Communication**: Frontend and backend exchange BAREWire-encoded binary messages over the WebSocket
4. **Reactivity**: Partas.Solid's fine-grained reactivity updates only the DOM nodes that changed

## Learn More

- [The WREN Stack Blog Post](https://speakez.io/blog/wren-stack/) - Full architectural deep-dive
- [Partas.Solid](https://github.com/parta/Partas.Solid) - F# bindings for SolidJS
- [Firefly](https://github.com/speakez-llc/Firefly) - F# to native compiler via MLIR/LLVM
- [BAREWire](https://github.com/speakez-llc/BAREWire) - Binary serialization framework
- [DaisyUI](https://daisyui.com/) - Tailwind CSS component library

## License

MIT
