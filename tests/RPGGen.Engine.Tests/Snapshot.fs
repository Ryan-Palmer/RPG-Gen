/// Text pinned to a committed file in `snapshots/`.
module RPGGen.Engine.Tests.Snapshot

open System
open System.IO
open Expecto

let private folder = Path.Combine(AppContext.BaseDirectory, "snapshots")

/// The text must equal the committed snapshot, whatever the line endings (git and the source files may turn either
/// way, as with cassette keys, #90). On a difference the new text is written beside the test run, so a
/// deliberate change can be inspected and copied over.
let snapshot (name: string) (actual: string) =
    let path = Path.Combine(folder, name)

    let same (first: string) (second: string) = first.ReplaceLineEndings "\n" = second.ReplaceLineEndings "\n"

    if not (File.Exists path) || not (same (File.ReadAllText path) actual) then
        let received = Path.Combine(Path.GetTempPath(), "rpggen-snapshot-" + name)
        File.WriteAllText(received, actual)
        failtestf "%s differs from its snapshot; the new text is in %s" name received
