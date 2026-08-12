/// WrenHello shared protocol — the single vocabulary both worlds compile.
///
/// This file is compiled twice:
///   - by Fable    (frontend, F#/Clef -> JavaScript via Partas.Solid track)
///   - by Composer (backend, Clef -> native binary)
///
/// Types only, no behavior: per BAREWire's WREN integration guidance, codecs
/// are per-side module functions (see Frontend/Codec.fs and Backend/Codec.fs)
/// so each side stays inside its compiler's proven surface. When BAREWire's
/// encoder/decoder compile under both Fable and Composer, those two codec
/// modules swap to binary framing without touching this file or the UI.
///
/// Wire format (interim, ASCII over the WebKit script-message bridge):
///   UI -> native:  "A|<int>"  Adjust by delta (delta may be negative)
///                  "R"        Reset the running total
///                  "X"        Close the window
///                  "M"        Maximize the window
///                  "U"        Restore (unmaximize) the window
///   native -> UI:  "E|<int>"  CounterChanged with the new running total
///                  "K"        Acknowledged (window command completed)
module WrenHello.Shared.Protocol

/// Commands the UI sends to the native backend.
/// (Positional payloads: named DU fields are outside Composer's proven
/// surface today — the payload of Adjust is the delta, which may be
/// negative; the payload of CounterChanged is the new running total.)
type Command =
    | Adjust of int
    | Reset
    | Close
    | Maximize
    | Restore

/// Events the native backend pushes to the UI. Every command gets a
/// response: counter commands answer with the new total, window commands
/// with an acknowledgement. (This also keeps the DU non-degenerate —
/// single-case DU matches currently mis-lower in Composer.)
type Event =
    | CounterChanged of int
    | Acknowledged
