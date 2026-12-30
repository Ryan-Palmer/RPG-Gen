// #474, #450: the things that may be told otherwise than the log has them. No model.
//   dotnet fsi spikes/things-474/candidates.fsx <out folder> <run folder>...
// A line for each thing of a page: one that lies where the party is as the page ends, and is new or named in the player's line
// or on the page; and one that came to a hero. `cases.jsonl` holds what the log has, `reader.jsonl` the same without it.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

type Line = { Scenario: string; Seed: int; Page: Page }

type Case =
    { Id: string
      /// lies-new, lies-old, gained-new, gained-old; kept: a hero's own, named in the player's line, off a fight round
      Kind: string
      Story: string
      Number: int
      Thing: string
      About: string
      Holder: string
      Before: string
      IsRound: bool
      /// The player's line names it.
      IsTyped: bool
      Input: string
      Acts: string list
      Beat: string
      Ops: string
      Narration: string }

let out, runs = fsi.CommandLineArgs |> Array.tail |> fun args -> args[0], args[1..]
Directory.CreateDirectory out |> ignore

let holder (world: World) (item: Item option) =
    match item |> Option.map _.Holder with
    | Some(HeldBy who) -> World.characterName world who
    | Some(InLocation place) when place = world.PartyLocation -> "lies here"
    | Some(InLocation place) -> "lies at " + Id.location place
    | Some other -> $"%A{other}"
    | None -> "not made"

let ofPage (run: string) (story: string) (before: World) (page: Page) =
    let after = Evolve.fold before (Evolve.pageEvents page)
    let isHeld (world: World) (item: Item) = match item.Holder with HeldBy who -> List.contains who world.Party | _ -> false

    [ for item in after.Items.Values do
          let old = before.Items.TryFind item.Id
          let age = if old.IsSome then "old" else "new"
          let isGone = item.Tags.Contains "destroyed" || item.Tags.Contains "hidden"
          let isTyped = Cues.namesThing page.Input item
          let here = item.Holder = InLocation after.PartyLocation || item.Holder = InLocation before.PartyLocation

          let kind =
              if isGone then None
              elif here && (old.IsNone || isTyped || Cues.namesThing page.Narration item) then Some("lies-" + age)
              elif isHeld after item && old |> Option.exists (isHeld before) && isTyped && not page.Round.IsSome then Some "kept"
              elif isHeld after item && not (old |> Option.exists (isHeld before)) then Some("gained-" + age)
              else None

          match kind with
          | Some kind ->
              { Id = $"{story}-p{page.Number}-{Id.item item.Id}"
                Kind = kind
                Story = $"{run}/{story}"
                Number = page.Number
                Thing = item.Name
                About = item.Description
                Holder = holder after (Some item)
                Before = holder before old
                IsRound = page.Round.IsSome
                IsTyped = isTyped
                Input = page.Input
                Acts = page.Actions |> List.map _.Intent
                Beat = page.Beat
                Ops = Json.serialize page.Requested
                Narration = page.Narration }
          | None -> () ]

let cases =
    [ for run in runs do
          let isKept = Environment.GetEnvironmentVariable "KEPT" = "1"

          let lines =
              File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
              |> Array.filter (fun line -> line <> "")
              |> Array.choose (fun line -> Json.deserialize<Line> line |> Result.toOption)

          for story, lines in lines |> Array.groupBy (fun line -> $"{line.Scenario}-{line.Seed}") do
              let pages = lines |> Array.map _.Page |> List.ofArray

              for index in 1 .. pages.Length - 1 do
                  yield! ofPage (Path.GetFileName run) story (Evolve.ofPages (List.take index pages)) pages[index] |> List.filter (fun case -> (case.Kind = "kept") = isKept) ]

let options = JsonSerializerOptions(Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)
File.WriteAllLines(Path.Combine(out, "cases.jsonl"), cases |> List.map (fun case -> JsonSerializer.Serialize(case, options)))

for (kind, isRound, isTyped), some in cases |> List.countBy (fun case -> case.Kind, case.IsRound, case.IsTyped) |> List.sort do
    printfn $"""{kind} {(if isRound then "round" else "page")} {(if isTyped then "typed" else "not typed")}: {some}"""

printfn $"{cases.Length} things"
