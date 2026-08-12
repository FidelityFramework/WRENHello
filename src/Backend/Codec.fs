/// Native-side codec for the shared protocol.
///
/// Decodes commands straight from the NUL-terminated C string the WebKit
/// script-message handler hands us (no intermediate string allocation),
/// and encodes events with the Fidelity.Platform Format intrinsics.
/// The wire format is documented in Shared/Protocol.fs.
module WrenHello.Backend.Codec

open WrenHello.Shared.Protocol

/// Parse a command payload from a NUL-terminated C string pointer; a stray
/// or malformed payload decodes to None and is ignored by the handler.
let decodeCommand (payload: nativeint) : option<Command> =
    let p = NativePtr.ofNativeInt<byte> payload
    let tag = int (NativePtr.get p 0)
    if tag = int 'A' then
        // "A|<int>" — hand-rolled decimal parse so negatives work
        let mutable pos = 2
        let mutable isNeg = false
        if int (NativePtr.get p pos) = int '-' then
            isNeg <- true
            pos <- pos + 1
        let mutable value = 0
        let mutable c = int (NativePtr.get p pos)
        while c >= int '0' && c <= int '9' do
            value <- value * 10 + (c - int '0')
            pos <- pos + 1
            c <- int (NativePtr.get p pos)
        // Statement-if, not a nested if-expression: expression-position
        // conditionals inside constructor arguments don't lower yet.
        if isNeg then value <- 0 - value
        Some (Adjust value)
    elif tag = int 'R' then Some Reset
    elif tag = int 'X' then Some Close
    elif tag = int 'M' then Some Maximize
    elif tag = int 'U' then Some Restore
    else None

/// Encode an event for the UI: "E|<total>" or "K".
let encodeEvent (ev: Event) : string =
    match ev with
    | CounterChanged total -> String.concat2 "E|" (Format.int total)
    | Acknowledged -> "K"
