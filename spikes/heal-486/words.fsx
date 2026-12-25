// #486, no model: could a clue move with its own words? Two reading sheets.
//   bash spikes/heal-486/run.sh .run/heal-build words.fsx <out folder> <pages.jsonl of test B>
// stay.md: test B's cases, the old clue as it is worded, with each possible holder (tuning only: they are read already).
// plans.md: 60 clues of saved plans and notebooks that a person or a thing holds: 30 of the fresh author's worlds, one a world, and 30 of
// the sample worlds, one a story. Drawn by hash.
#load "cases.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open RPGGen.Eval
open Cases

let out, fresh =
    match fsi.CommandLineArgs with
    | [| _; out; fresh |] -> out, fresh
    | _ -> failwith "words.fsx <out folder> <pages.jsonl>"

Directory.CreateDirectory out |> ignore
let order (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("words-486" + text)))
let save (name: string) (lines: string list) = File.WriteAllLines(Path.Combine(out, name), lines)
let openings = openingsOf true [| fresh |]
let cases = casesOf openings

let pairs =
    [ for kind, pages, world, loss in cases do
          for carrier in loss.Carriers -> kind, pages, world, loss, carrier ]
    |> List.sortBy (fun (_, _, world, loss, carrier) -> order (loss.Clue.Text + Healing.siteId carrier.Site))

save
    "stay.md"
    [ for index, (_, pages, world, loss, carrier) in List.indexed pairs do
          yield $"## {index + 1}\n"

          for page in pages do
              yield $"**Page {page.Number}.** {page.Narration}\n"

          yield $"- The clue: {loss.Clue.Text}"
          yield $"- It was with {Healing.siteName world loss.Clue.Site}, who or which {loss.How}."
          yield $"- It could now be with, or at: {Healing.siteName world carrier.Site} ({carrier.Why})\n" ]

save "stay-key.txt" [ for index, (kind, _, _, loss, carrier) in List.indexed pairs -> $"{index + 1}\t{kind}\t{Healing.siteId carrier.Site}\t{loss.Clue.Text}" ]

let used = cases |> Array.map (fun (_, _, _, loss) -> loss.Clue.Text) |> Set.ofArray

/// The clues that a person or a thing holds, not the party's own gear.
let held (page: Page) =
    let world = Evolve.ofPages [ page ]

    [ for secret in world.Notebook.Secrets do
          for clue in secret.Clues do
              let partys =
                  match clue.Site with
                  | OnThing id ->
                      World.tryItem id world
                      |> Option.bind (fun item -> Notebook.outermost world Set.empty item.Holder)
                      |> Option.exists (function
                          | HeldBy who -> List.contains who world.Party
                          | _ -> false)
                  | WithPerson id -> List.contains id world.Party
                  | _ -> true

              if not partys && not (used.Contains clue.Text) then
                  world.Bible.Title, Healing.siteName world clue.Site, clue.Site.IsWithPerson, secret.Truth, clue.Text ]

let one group = group |> Array.choose (held >> List.sortBy (fun (_, _, _, _, text) -> order text) >> List.tryHead) |> Array.distinctBy (fun (_, _, _, _, text) -> text) |> Array.sortBy (fun (_, _, _, _, text) -> order text)

let saved =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.map (fun run -> Path.Combine(run, "pages.jsonl"))
    |> Array.filter File.Exists

let old = openingsOf false saved |> one
let new' = one openings
printfn "%d pairs of %d cases; plans: %d fresh worlds and %d saved openings have a clue to draw" pairs.Length cases.Length new'.Length old.Length

let drawn =
    Array.append (Array.truncate 30 new' |> Array.map (fun row -> "fresh", row)) (Array.truncate 30 old |> Array.map (fun row -> "sample", row))
    |> Array.sortBy (fun (_, (_, _, _, _, text)) -> order (text + "mix"))

save
    "plans.md"
    [ for index, (_, (_, holder, person, secret, text)) in Array.indexed drawn do
          let what = if person then "a person, or people" else "a thing"
          yield $"## {index + 1}\n"
          yield $"- Holder: {holder} ({what})"
          yield $"- The clue: {text}"
          yield $"- It points to: {secret}\n" ]

save
    "plans-key.txt"
    [ for index, (from, (title, holder, person, _, _)) in Array.indexed drawn do
          let what = if person then "person" else "thing"
          $"{index + 1}\t{from}\t{what}\t{title}\t{holder}" ]
