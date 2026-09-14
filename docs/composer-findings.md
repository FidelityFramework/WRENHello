# Composer/Farscape findings from the WrenHello bring-up (2026-08-11)

WrenHello is the first application to exercise custom DUs, string building, shared protocol types, and GObject-signal callbacks through Composer — surface that HelloWayland deliberately engineered around. Bringing it up end-to-end surfaced the findings below. Each was worked around **inside WrenHello only** (no compiler or binding-repo changes); every workaround is comment-tagged at its site with the reason and its remove-when condition.

Toolchain: `composer` 0.0.2+291b9d7 (global dotnet tool), Arch Linux, webkit2gtk-4.1. Final result: clean build in ~6.3 s, working binary.

---

## 1. PSG type-checking does not scale to the full Farscape binding sets

The dependency bisect (trivial `main`, one binding project added at a time):

| Dependency set | PSG type-check |
|---|---|
| Fidelity.Platform + Fidelity.Libc | 3 s |
| + Fidelity.Gobject (18 sources) | 17 s |
| + Fidelity.Gtk3 (~406 sources) | never finishes (>7 min, killed) |

Even the **unchanged March 2026 Main.fs** (which compiled in seconds then) now stalls, so this is purely the post-regeneration binding volume. All transitive dependency sources are type-checked on every compile (`SourceResolver.getAllSourcesInOrder`), and cost grows superlinearly.

**Workaround:** `WrenHello.fidproj` lists only the ~11 GTK3 binding files actually consumed as direct project sources (precedent: the original `WrenHello.fidproj.backup`). Type-check drops to ~2-4 s.

**Note:** `Fidelity.Gtk3.fidproj` also lists some sources twice (e.g. Window) — dedup would help regardless.

## 2. Farscape `*Api` errno wrappers do not compile (`describe` unresolved)

Every `Fidelity.Libc` Api wrapper (IO, Memory, Socket, Process, FileStat, String, DynamicLink) begins:

```fsharp
open Fidelity.Libc.Errno
open Fidelity.Libc.Errno.Errno
let captureErrno () : string =
    describe (NativePtr.read (NativePtr.ofNativeInt (__errno_location ())))
```

CCS reports `FS0001: The value or constructor 'describe' is not defined` in all seven files — resolution through the nested-module open fails. The errors are demoted to `info … [unreachable]` unless the module becomes reachable.

**Sub-finding (reachability semantics):** `open Fidelity.Libc.DynamicLink` (the *raw* module) pulled the broken *child* module `DynamicLink.Api` into reachability and made its error fatal, while fully-qualified calls (`Fidelity.Libc.DynamicLink.dlsym …`) left it unreachable. Main.fs therefore uses qualified calls for DynamicLink and Memory.

**Fix belongs in:** the Farscape generator (qualify as `Errno.describe`, or emit a single open), not hand-edits to generated files.

## 3. Enum and typedef types in generated signatures do not lower

`NativeType.TError: Unknown type: GConnectFlags` (then `GtkWindowType`, `gint`, `gboolean` in turn) during MiddleEnd→BackEnd lowering, for any *reachable* generated function whose signature mentions them. Type-checking accepts them; lowering does not.

**Workaround:** app-local `[<FidelityExtern>]` declarations with scalar types (`int` where C has an enum/typedef) — ABI-identical, the documented HelloWayland pattern (`src/Gpu/Fill.clef`). See the extern block at the top of `src/Backend/Main.fs`.

## 4. Cross-module `let` VALUE bindings do not lower; `[<Literal>]` does

```text
[ERROR] Binding 'indexHtml': Value not yet witnessed (non-entry binding without SSA)
[ERROR] FieldGet: Struct value not yet witnessed (field 'Pointer')
```

A plain `let indexHtml = "…"` in `EmbeddedAssets` referenced from `Main` fails BackEnd witnessing. Marking it `[<Literal>]` inlines the constant at the use site and works — matching what Composer's own `docs/WebView_Build_Integration.md` prescribes for the weld.

**Positive result:** a 38.7 KiB `[<Literal>]` string lands in `.rodata` and loads into the WebView without issue.

## 5. Nested DU patterns are unsupported

`Error: Unsupported tuple element pattern in DU payload` for `| Some (Adjust delta) -> …`. Flattening to two sequential single-level matches compiles. (The DU also moved from a named payload `Adjust of delta: int` to positional `Adjust of int` in the same change, so the named variant is not independently exonerated.)

## 6. If-expressions in argument position do not lower

`[ERROR] IfThenElse: Node … not yet witnessed` for `Some (Adjust (if isNeg then -value else value))`. Statement-if mutating a local, then using the local, works (`src/Backend/Codec.fs`).

## 7. Single-case DU matches emit malformed MLIR

A `match` over a **one-case** DU emits its case body with the `scf.if` wrapper elided but the region terminator kept, producing either

```mlir
scf.yield %v39 : memref<?xi8>
func.return %v52 : memref<?xi8>   // %v52 never defined
```

(value-position match) or a bare orphan `scf.yield` (statement-position match into a mutable). `mlir-opt` rejects both. Multi-case matches lower correctly (samples 05/08/09 shapes).

**Workaround:** `Event` gained a second case (`Acknowledged`) — which is also better protocol design (every command now gets a response). If a protocol legitimately has one event, this bug forces a phantom case.

## 8. Extern library attribute names become `-l` flags verbatim

`clang failed: /usr/bin/ld: cannot find -lwebkit2gtk` — the Farscape attribute is `[<FidelityExtern("webkit2gtk", …)>]` but the soname is `libwebkit2gtk-4.1.so`. Note `PlatformBindingResolution.fs` (~line 174) says non-`"c"` externs should be dlopen'd at runtime and *not* linked, while the link line clearly received `-lwebkit2gtk` — the two mechanisms disagree somewhere.

**Workaround:** all WebKit calls are app-local externs in `Main.fs` with soname-accurate names (`webkit2gtk-4.1`; `javascriptcoregtk-4.1` for the two `jsc_*` calls, which live in a separate library that ld does not resolve transitively). The WebKit binding sources are not compiled at all.

## 9. Computed memref strings are not reliably NUL-terminated at `.Pointer`

Observed at runtime: passing a `String.concat2`-built string's `.Pointer` to `webkit_web_view_run_javascript` (which reads to NUL) intermittently executed trailing garbage from adjacent memory — the page reported `SyntaxError: Unexpected identifier 'nt_idle'` (a fragment of a neighboring symbol) and those events were silently lost. Clef strings are length-carried memrefs; a NUL terminator after the content is not guaranteed. **Workaround:** prefer C APIs that take an explicit length (`webkit_web_view_evaluate_javascript` with `gssize length`); when only a NUL-reading API exists, the terminator must be appended explicitly. Literal strings did not exhibit the problem in this app (the embedded HTML and signal names worked via NUL-reading APIs), so this may be specific to concat-produced heap strings.

## 10. Positive results proven by the working binary

- `-rdynamic` + dotted-name export works exactly as designed: `dlsym(RTLD_DEFAULT, "WrenHello.Backend.Main.onWrenMessage")` resolves a top-level Clef function and GObject `script-message-received::wren` invokes it — the HelloWayland listener pattern transfers cleanly to GObject signals.
- DUs pass between Clef functions as by-value `memref<9xi8>`; the shared `Protocol.fs` compiles unmodified under both Fable and Composer.
- `String.concat2` + `Format.int` + `Parse`-style byte loops, malloc'd state slots with dual typed views (`NativePtr.ofNativeInt<nativeint>` / `<int64>`), and nested option-match fallthrough chains all lower and run.
- Full pipeline: FrontEnd ~2 s, MiddleEnd ~4 s, MLIRLower + link < 0.5 s.

## Also fixed/pinned along the way (frontend track)

- Published `Partas.Solid.FablePlugin` 2.1.3 is ABI-bound to `Fable.AST 5.0.0-beta.2`: Fable CLI **5.0.0-alpha.14** is required (newer CLIs throw MethodNotFound on `Fable.AST.Fable.Ident..ctor`). Pinned in `.config/dotnet-tools.json`, same as the Partas.Solid repo.
- `dotnet fable` needs an `.fsproj`; `src/Frontend/Frontend.fsproj` + `vite-plugin-singlefile` + `scripts/weld.js` now form the working weld (`npm run build`).

---

## 2026-09-14: the numeric model and the typed native bindings

Toolchain: Composer built from the current tree (`0.0.2+e8cd06e`, the numeric model), Farscape from the current tree, webkit2gtk-4.1. WrenHello 0.3.0 compiles and runs.

- Findings 1, 3 and 8 are closed by regeneration: the backend depends on `Fidelity.Gtk3.Native`, `Fidelity.GObject.Native` and `Fidelity.WebKit.Native`, narrow packages generated from `*.native.pilot.toml` profiles that type-check in seconds; enum and typedef parameters are `int` with declared widths; the pilots' `library` names are the sonames.
- Finding 2 no longer applies: the Libc package is not a dependency.
- Finding 4 stands: `EmbeddedAssets.IndexHtml` remains a `[<Literal>]`. Its size is now governed by the platform description. The default Linux profile budgets one page of `.rodata`, so WrenHello selects `Fidelity.Platform/Profiles/Linux_x86_64_WrenHello` (32 pages).
- Findings 5, 6 and 7 stand as written; the code keeps single-level matches, statement-ifs and the two-case `Event`.
- Finding 9 stands; `webkit_web_view_evaluate_javascript` is still called with the explicit length.
- Finding 10's `dlsym` pattern is retired: each signal is connected through the package's generated bridge (`connectUserContentManagerScriptMessageReceived`, `connectWidgetDestroy`), whose listener records and callback descriptors Farscape reads from GObject introspection data; the handler is a module function supplied through `FnPtr.ofFunction`.
- `Format.int` is an ordinary library binding in `Fidelity.Platform/Environments/Linux/x86_64/Format.clef`. That unmigrated package does not compile under the numeric model and is outside WrenHello's dependencies; `Codec.fs` formats the bounded counter. Range notes (CCS8011) are informational; the counter is clamped to ±999,999,999.
- The September compiler rejects optional function-pointer extern arguments. The FFI specification nevertheless requires `Option<FnPtr<_>>` for nullable callback slots; this is an unresolved specification/implementation discrepancy. A nonnull callback uses a declared native entry. Null never becomes an interior callback input.

## Closed-handler landing (2026-09-14)

The application now consumes `Fidelity.WebKit.Desktop`. Closed callback specialization uses a binding-owned `ClosedCallbackDescriptor` factory plus the native field's `CallbackDescriptor`. It accepts immutable closed module handlers, preserves the native entry ABI, and exposes only copied bytes and a count to the command handler. The implementation does not allocate captured environments or introduce a callback registry. The desktop binding retains and releases native evaluation resources and retires message dispatch before destruction.

The integration required compiler fixes for saturated inline calls: definition-site scope, declared argument types, fresh generic annotations, and exactly-once eager argument evaluation. Those are compiler semantics, not application adaptations. The compiler's closed-callback regression suite and a native argument-order witness cover them.

A separate mutable scalar record-field defect was observed while probing registration state: a field initialized to `0` selected byte storage, but assigning a native 64-bit signal id emitted an `i64` store into `memref<1xi8>`, rejected by `mlir-opt`. The probe's failing IR was `/tmp/composer-998365/output.target.mlir:2119`. This remains a compiler finding. The desktop binding represents absence with `option<int>` and clears it before disconnection; its compiled native lifecycle gate exercises the resulting representation. No width-named source type or native-address cast is used.

The native UI gate in `tests/native-ui` compiles the actual project dependency graph and exercises the actual embedded frontend, including malformed and oversized messages and commands queued behind close. The scalar/void callback ABI gate lives in Farscape's `tests/native-callbacks`.
