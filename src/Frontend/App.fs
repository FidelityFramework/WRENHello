/// WREN Stack demo — the UI, in Partas.Solid (SolidJS via Fable).
/// Everything visible is rendered by the system WebView; every action below
/// round-trips through the native Clef backend via the shared protocol.
module WrenHello.Frontend.App

open Partas.Solid
open WrenHello.Shared.Protocol
open WrenHello.Frontend

[<SolidComponent>]
let App () =
    // ── Model ────────────────────────────────────────────────────────────
    // The Elmish conceit, stretched across the process boundary: these
    // signals are the model, but the counter's source of truth is the
    // NATIVE side — the binary is the update function.
    let total, setTotal = createSignal 0

    // ── Update ───────────────────────────────────────────────────────────
    // dispatch sends a Command across the bridge; the native update runs;
    // an Event comes back and folds into the model. Each hop is echoed to
    // the WebView console (right-click → Inspect Element → Console) with
    // its wire payload, so the round-trip is visible in the inspector.
    let dispatch (cmd: Command) =
        let wire = Codec.encodeCommand cmd
        Interop.consoleLog $"→ {wire}  ·  %A{cmd}"
        Interop.postMessage wire

    Interop.setDispatch (fun payload ->
        match Codec.decodeEvent payload with
        | Some ev ->
            Interop.consoleLog $"← {payload}  ·  %A{ev}"
            match ev with
            | CounterChanged t -> setTotal t
            | Acknowledged -> ()
        | None -> Interop.consoleLog $"← {payload}  ·  (undecodable)")

    Interop.consoleLog "· welded UI awake from .rodata — bridge ready"

    // Theme is pure frontend state — a signal flip, no bridge round-trip.
    // (Contrast with the counter below, whose truth lives in the binary.)
    // Palette + persistence pattern lifted from braidpoint-site.
    let initialDark = Interop.getSavedTheme () <> "light"
    let dark, setDark = createSignal initialDark
    Interop.setTheme (if initialDark then "dark" else "light")
    let toggleTheme () =
        let next = not (dark ())
        setDark next
        let name = if next then "dark" else "light"
        Interop.setTheme name
        Interop.saveTheme name

    div(class' = "flex flex-col h-screen bg-base-100 text-base-content") {

        // 1. Top application bar with native window controls
        div(class' = "navbar bg-base-300 min-h-10 px-4 border-b border-base-content/10") {
            div(class' = "flex-1") {
                span(class' = "text-sm font-bold uppercase tracking-widest opacity-70") {
                    "WREN Hello"
                }
            }
            div(class' = "flex-none gap-2") {
                button(
                    class' = "btn btn-ghost btn-xs btn-circle",
                    onClick = fun _ -> toggleTheme ()
                ) { if dark () then "☀" else "🌙" }
                button(
                    class' = "btn btn-ghost btn-xs btn-circle",
                    onClick = fun _ -> dispatch Restore
                ) { "◻" }
                button(
                    class' = "btn btn-ghost btn-xs btn-circle",
                    onClick = fun _ -> dispatch Maximize
                ) { "▲" }
                button(
                    class' = "btn btn-error btn-xs btn-circle text-error-content",
                    onClick = fun _ -> dispatch Close
                ) { "✕" }
            }
        }

        // 2. Main content
        div(class' = "flex-1 flex items-center justify-center") {
            div(class' = "card w-[28rem] bg-base-200 shadow-xl") {
                div(class' = "card-body items-center text-center") {
                    h2(class' = "card-title text-primary text-3xl") { "WREN Stack" }
                    // Teal is the highlight color — one accent line, no more
                    p(class' = "text-accent font-semibold") { "WebView + Reactive + Embedded + Native" }

                    // The stack triptych states the WREN architecture (the
                    // interim bridge transport is documented in the README).
                    div(class' = "font-mono text-xs bg-base-300 rounded-box p-4 mt-2 text-left leading-relaxed") {
                        div() { "Frontend: Partas.Solid → Fable → SolidJS" }
                        div() { "Backend: Clef → Composer → Native Binary" }
                        div() { "Bridge: Signals → BAREWire → WebSocket" }
                    }

                    // The counter: state lives in the native binary; every
                    // click sends a Command and the display follows the Event.
                    div(class' = "text-5xl font-bold tabular-nums my-4") {
                        $"{total ()}"
                    }
                    div(class' = "flex gap-2 justify-center") {
                        button(class' = "btn", onClick = fun _ -> dispatch (Adjust -5)) { "−5" }
                        button(class' = "btn", onClick = fun _ -> dispatch (Adjust -1)) { "−1" }
                        button(class' = "btn btn-primary", onClick = fun _ -> dispatch (Adjust 1)) { "+1" }
                        button(class' = "btn btn-primary", onClick = fun _ -> dispatch (Adjust 5)) { "+5" }
                    }
                    div(class' = "card-actions mt-3") {
                        button(class' = "btn btn-ghost btn-sm", onClick = fun _ -> dispatch Reset) { "Reset" }
                    }
                    p(class' = "text-xs opacity-60 mt-2") {
                        "The sum lives in the native binary — every click round-trips the bridge."
                    }
                }
            }
        }

        // 3. Status bar
        div(class' = "p-1 bg-base-300 text-[10px] text-center opacity-50") {
            "Partas.Solid UI • native Clef backend • welded by Fable + Composer"
        }
    }
