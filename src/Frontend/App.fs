namespace WrenHello.Frontend

open Partas.Solid
open WrenHello.Shared
open Fidelity.WebView.Fable

[<SolidComponent>]
let App () =
    let codec = WindowCommandCodec() :> IBARECodec<WindowCommand>

    let sendCommand action =
        let cmd = { Action = action }
        // Call the native handler registered as "WindowControl"
        // Note: Using a placeholder for the actual BAREWire-over-WebView logic
        Fable.ipc.call("WindowControl", "Base64_Encoded_BAREWire_Payload") |> ignore

    // Standard Desktop UI Layout using DaisyUI
    div(class' = "flex flex-col h-screen bg-base-100 text-base-content") {
        
        // 1. Top Application Bar (Standard Conventions)
        div(class' = "navbar bg-base-300 min-h-10 px-4 border-b border-base-content/10") {
            div(class' = "flex-1") {
                span(class' = "text-sm font-bold uppercase tracking-widest opacity-70") { "WREN Hello World" }
            }
            div(class' = "flex-none gap-2") {
                // Window Controls
                button(
                    class' = "btn btn-ghost btn-xs btn-circle",
                    onClick = fun _ -> sendCommand Restore
                ) { "\u25FB" } // Restore icon
                
                button(
                    class' = "btn btn-ghost btn-xs btn-circle",
                    onClick = fun _ -> sendCommand Maximize
                ) { "\u25B2" } // Maximize icon
                
                button(
                    class' = "btn btn-error btn-xs btn-circle text-error-content",
                    onClick = fun _ -> sendCommand Close
                ) { "\u2715" } // Close icon
            }
        }

        // 2. Main Content
        div(class' = "flex-1 flex items-center justify-center") {
            div(class' = "card w-96 bg-base-200 shadow-xl") {
                div(class' = "card-body items-center text-center") {
                    h2(class' = "card-title text-primary") { "Native Fusion Success!" }
                    p() { "This UI is rendered by WebKit but controlled by F# Native." }
                    div(class' = "card-actions mt-4") {
                        button(
                            class' = "btn btn-primary",
                            onClick = fun _ -> sendCommand Close
                        ) { "Close Application" }
                    }
                }
            }
        }

        // 3. Status Bar
        div(class' = "p-1 bg-base-300 text-[10px] text-center opacity-50") {
            "Powered by Firefly + Fable + BAREWire"
        }
    }
