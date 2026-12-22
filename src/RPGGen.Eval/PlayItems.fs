/// Eval items harvested from play (#229; docs/evals.md "Items from play"): one self-contained JSON file per page, in
/// evals/labelled/play/, holding the item and the pages before it. Committing a file is what adds it to a set; a
/// person writes its label first. Written by `harvest` (Harvest.fs); read by the `play` sets and by `Fixtures`.
module RPGGen.Eval.PlayItems

open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open RPGGen.Engine

/// The field names are the JSON's: `Labelled.load` and `ResolverSet.load` read them from this file.
type ItemLine =
    {
        fixture: string
        /// "tune" or "confirm", fixed when the item is made (`halfOf`).
        half: string
        input: string
        /// The Interpreter label; "" until a person writes one.
        label: string
        /// The page's actions after the Interpreter's checks, and its d20 faces (the Resolver set's inputs). Damage
        /// dice are not saved on a page.
        actions: PlannedAction list
        dice: int list
        /// The Resolver labels; empty until a person writes them.
        labels: string list
    }

/// The parts of a file that are read back.
type ItemFile =
    { items: ItemLine list
      pages: Page list }

let private prefix = "play-"

let isPlay (fixture: string) = fixture.StartsWith(prefix, StringComparison.Ordinal)

let private sha (text: string) = SHA256.HashData(Encoding.UTF8.GetBytes text)

/// The half an item belongs to: from the player's words alone, so the same words never sit in both halves (scripted
/// stories repeat them), and no other item, run or order of harvesting can move it.
let halfOf (input: string) =
    let words = input.Split([| ' '; '\t'; '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries)
    let normal = String.Join(" ", words).ToLowerInvariant()
    if (sha normal).[0] % 2uy = 0uy then "tune" else "confirm"

/// The item's fixture name, from the words and everything that happened before the page (not its timings, which
/// differ between two copies of one story).
let idOf (before: Page list) (input: string) =
    let history = before |> List.collect _.Events |> Json.serialize
    prefix + Convert.ToHexStringLower(sha (input + "\n" + history)).Substring(0, 12)

/// Where committed items live.
let folder (repoRoot: string) = Path.Combine(repoRoot, "evals", "labelled", "play")

let private read (path: string) =
    match Json.deserialize<ItemFile>(File.ReadAllText path) with
    | Ok file -> file
    | Error error -> failwith $"{path}: {error}"

/// The pages before a committed item's page.
let pages (directory: string) (fixture: string) = (read (Path.Combine(directory, fixture + ".json"))).pages

/// The committed items of one half, in file-name order. No folder: none.
let items (directory: string) (half: string) =
    if not (Directory.Exists directory) then
        []
    else
        [ for path in Directory.GetFiles(directory, prefix + "*.json") |> Array.sort do
              for item in (read path).items do
                  if item.half = half then
                      yield item ]
