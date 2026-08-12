/// Frontend-side codec for the shared protocol.
/// Same wire format as Backend/Codec.fs (documented in Shared/Protocol.fs),
/// written in Fable-friendly idioms.
module WrenHello.Frontend.Codec

open WrenHello.Shared.Protocol

let encodeCommand (cmd: Command) : string =
    match cmd with
    | Adjust delta -> $"A|{delta}"
    | Reset -> "R"
    | Close -> "X"
    | Maximize -> "M"
    | Restore -> "U"

let decodeEvent (payload: string) : Event option =
    if payload.StartsWith "E|" then
        match System.Int32.TryParse (payload.Substring 2) with
        | true, total -> Some (CounterChanged total)
        | _ -> None
    elif payload = "K" then Some Acknowledged
    else None
