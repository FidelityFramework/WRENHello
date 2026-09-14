/// Native application state and protocol. Desktop binding owns the foreign boundary.
module WrenHello.Backend.Main

open Fidelity.WebKit.Desktop
open WrenHello.Shared.Protocol
open WrenHello.Backend

let mutable private total: int = 0
let mutable private window: option<Window> = None

let private pushEvent (event: Event) : unit =
    match window with
    | None -> ()
    | Some view ->
        let payload = Codec.encodeEvent event
        evaluate view (String.concat2 (String.concat2 "window.wrenDispatch('" payload) "')")

let private onMessage (bytes: int array) (count: int) : unit =
    match Codec.decodeCommand bytes count with
    | None -> ()
    | Some command ->
    match command with
    | Adjust delta ->
        total <- Codec.bound (total + delta)
        pushEvent (CounterChanged total)
    | Reset ->
        total <- 0
        pushEvent (CounterChanged 0)
    | Close ->
        match window with
        | None -> ()
        | Some view -> close view
    | Maximize ->
        match window with
        | None -> ()
        | Some view -> maximize view
        pushEvent Acknowledged
    | Restore ->
        match window with
        | None -> ()
        | Some view -> restore view
        pushEvent Acknowledged

[<EntryPoint>]
let main _ =
    match create "WREN Hello" 1024 768 with
    | None ->
        Console.writeln "WrenHello: failed to create the desktop view"
        1
    | Some view ->
        window <- Some view
        if Fidelity.WebKit.Desktop.onMessage view "wren" onMessage then
            run view EmbeddedAssets.IndexHtml
            window <- None
            0
        else
            discard view
            window <- None
            Console.writeln "WrenHello: failed to register its message channel"
            1
