/// Native-side codec for the shared protocol.
///
/// Commands arrive as the bytes of the script-message string, copied into a
/// bounded buffer by the handler; events leave as text for the page. The wire
/// format is documented in Shared/Protocol.fs.
module WrenHello.Backend.Codec

open WrenHello.Shared.Protocol

/// Largest counter magnitude the protocol carries.
[<Literal>]
let MaxTotal = 999999999

/// The value clamped to [-MaxTotal, MaxTotal].
let bound (value: int) : int =
    if value > MaxTotal then MaxTotal
    elif value < 0 - MaxTotal then 0 - MaxTotal
    else value

/// Parse a command from the first `count` bytes of its UTF-8 text; a stray or
/// malformed payload decodes to None and is ignored by the handler.
/// Tags: 'A' 65, 'R' 82, 'X' 88, 'M' 77, 'U' 85; '|' 124, '-' 45, digits 48..57.
let decodeCommand (bytes: int array) (count: int) : option<Command> =
    if count < 1 || count > Array.length bytes then None
    else
    let tag = Array.get bytes 0
    if tag = 65 && count >= 3 && Array.get bytes 1 = 124 then
        let mutable pos = 2
        let mutable negative = false
        if Array.get bytes pos = 45 then
            negative <- true
            pos <- pos + 1
        let firstDigit = pos
        let mutable value = 0
        let mutable valid = pos < count
        while valid && pos < count do
            let digit = Array.get bytes pos
            if digit < 48 || digit > 57 || value > 99999999 then
                valid <- false
            else
                value <- value * 10 + (digit - 48)
                pos <- pos + 1
        if not valid || pos = firstDigit then None
        elif negative then Some (Adjust (0 - value))
        else Some (Adjust value)
    elif count <> 1 then None
    elif tag = 82 then Some Reset
    elif tag = 88 then Some Close
    elif tag = 77 then Some Maximize
    elif tag = 85 then Some Restore
    else None

let private digit (d: int) : string =
    if d = 0 then "0" elif d = 1 then "1" elif d = 2 then "2" elif d = 3 then "3"
    elif d = 4 then "4" elif d = 5 then "5" elif d = 6 then "6" elif d = 7 then "7"
    elif d = 8 then "8" else "9"

/// Decimal text of a value within [-MaxTotal, MaxTotal].
let private decimal (value: int) : string =
    let magnitude = if value < 0 then 0 - value else value
    if magnitude = 0 then "0"
    else
    let mutable rest = magnitude
    let mutable text = ""
    let mutable places = 0
    while rest > 0 && places < 10 do
        text <- String.concat2 (digit (rest % 10)) text
        rest <- rest / 10
        places <- places + 1
    if value < 0 then String.concat2 "-" text else text

/// Encode an event for the UI: "E|<total>" or "K".
let encodeEvent (ev: Event) : string =
    match ev with
    | CounterChanged total -> String.concat2 "E|" (decimal (bound total))
    | Acknowledged -> "K"
