// #288 offline (no model). Two things over the saved eval stories with an arc:
// 1. acts.fsx's row "needs a place the party is not in", split by why, with that script's own exclusions.
// 2. What StoryArc.unkey changes: the pages whose "next turn" line (in the Resolver's note and in the beat question)
//    now reads differently. That is the most that could now count: only the model can say what it would then write.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/act-one-288/replay.fsx <fewest pages> [<out file>]
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = fsi.CommandLineArgs[1] |> int

type Row =
    { Story: string
      /// Why the needed place is not the party's, when that is what the page waited for.
      Elsewhere: string option
      /// The beat whose line was in the note, and whether it happened on this page.
      Asked: bool
      Ready: bool
      Reached: bool
      /// The line before and after `unkey`.
      Changed: (string * string) option }

let rows (story: string) (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    let steps = List.zip (List.truncate pages.Length worlds) pages

    let firstEnd =
        pages
        |> List.tryPick (fun page ->
            StoryArc.eventsOf page
            |> List.tryPick (fun event ->
                match event with
                | ActEnded(1, _) -> Some page.Number
                | _ -> None))

    [ for before: World, page: Page in steps do
          if page.Number > 0 && page.Round.IsNone && before.Arc.IsSome && not (World.partyDead before) then
              let arc = before.Arc.Value
              let next = StoryArc.nextTurn before

              let reached =
                  StoryArc.eventsOf page |> List.exists (fun event -> event.IsBeatReached)

              let changed =
                  next
                  |> Option.bind (fun beat ->
                      let plain = StoryArc.unkey before arc.Cast beat.What
                      if plain = beat.What then None else Some(beat.What, plain))

              let inActOne = firstEnd |> Option.forall (fun ended -> page.Number <= ended)

              let down =
                  before.Party |> List.forall (fun id -> before.Characters[id].Hp.Current <= 0)

              let needs =
                  match next with
                  | Some beat -> beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc)
                  | None -> []

              let places =
                  needs |> List.filter (fun entry -> entry.Kind = CastPlace && not (StoryArc.present before entry))

              let elsewhere =
                  match next with
                  | Some beat when
                      inActOne
                      && not reached
                      && not down
                      && not (StoryArc.waits before)
                      && not places.IsEmpty
                      ->
                      let here = before.Locations[before.PartyLocation].Name
                      let has (whole: string) (part: string) = whole.Contains(part, StringComparison.OrdinalIgnoreCase)
                      let bare (name: string) = if name.StartsWith "The " then name.Substring 4 else name

                      Some(
                          if places |> List.exists (fun entry -> entry.Bound.IsNone) then
                              "a needed place was never made"
                          elif changed.IsSome && beat.What.Contains "[" then
                              "the words carry a key"
                          elif places |> List.exists (fun entry -> StoryArc.sameName entry.Name here) then
                              "the party is in a second place of the same name"
                          elif places |> List.exists (fun entry -> has here (bare entry.Name)) then
                              "the party is in a part of it (its name holds the place's)"
                          elif places |> List.exists (fun entry -> has beat.What (bare entry.Name)) then
                              "the words name the old place"
                          else
                              "the words name no place"
                      )
                  | _ -> None

              let ready =
                  next.IsSome
                  && not down
                  && not (StoryArc.waits before)
                  && needs |> List.forall (StoryArc.present before)

              yield
                  { Story = story
                    Elsewhere = elsewhere
                    Asked = next.IsSome
                    Ready = ready
                    Reached = reached
                    Changed = changed } ]

let all =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && not (folder.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for name, seed, pages in stories do
                      if pages.Length >= fewest && (Evolve.ofPages pages).Arc.IsSome then
                          yield! rows $"{Path.GetFileName folder}/{name}/{seed}" pages ]

let stories (found: Row list) = found |> List.map _.Story |> List.distinct |> List.length
let reached (found: Row list) = found |> List.filter _.Reached |> List.length
let elsewhere = all |> List.filter _.Elsewhere.IsSome
printfn "%d turn pages of %d stories" all.Length (stories all)
printfn "\n1. Needs a place the party is not in: %d act 1 pages in %d stories" elsewhere.Length (stories elsewhere)

for why, found in elsewhere |> List.countBy _.Elsewhere.Value |> List.sortByDescending snd do
    printfn "  %4d %s" found why

let asked = all |> List.filter _.Asked
let changed = asked |> List.filter _.Changed.IsSome
printfn "\n2. Pages with a next-turn line: %d, a beat happened on %d" asked.Length (reached asked)
printfn "   unkey changes the line on %d of them, in %d stories; a beat happened on %d" changed.Length (stories changed) (reached changed)

printfn
    "   of those, all the beat needs was with the party on %d, where a beat happened on %d"
    (changed |> List.filter _.Ready).Length
    (changed |> List.filter _.Ready |> reached)

let ready = asked |> List.filter (fun row -> row.Ready && row.Changed.IsNone)
printfn "   base rate, ready with all it needs and an unchanged line: %d of %d" (reached ready) ready.Length

if fsi.CommandLineArgs.Length > 2 then
    File.WriteAllLines(
        fsi.CommandLineArgs[2],
        changed
        |> List.map _.Changed.Value
        |> List.distinct
        |> List.map (fun (old, plain) -> $"- {old}\n+ {plain}")
    )
