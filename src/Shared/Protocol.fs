namespace WrenHello.Shared

open BAREWire.Core
open BAREWire.Encoding

/// Actions the UI can request the Native Host to perform.
type WindowAction =
    | Close
    | Maximize
    | Restore

/// The command message sent over IPC.
[<Struct>]
type WindowCommand = {
    Action: WindowAction
}

/// Static Codec for WindowCommand.
/// This is witnessed by both Fable and Firefly.
type WindowCommandCodec() =
    interface IBARECodec<WindowCommand> with
        member _.Encode (buffer: IBuffer) (value: WindowCommand) =
            let tag = 
                match value.Action with
                | Close -> 0UL
                | Maximize -> 1UL
                | Restore -> 2UL
            Encoder.writeUInt buffer tag
        
        member _.Decode (data: Span<byte>) (offset: byref<int>) =
            let tag = int data.[offset]
            offset <- offset + 1
            let action =
                match tag with
                | 0 -> Close
                | 1 -> Maximize
                | 2 -> Restore
                | _ -> Close // Default
            { Action = action }
