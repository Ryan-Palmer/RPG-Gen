/// #455 and #450, offline: where the player's own line takes up a thing that lies here, or puts down a thing that a hero has, and where the
/// state has the thing when the page ends. Also: how many new things a page leaves here. No model. The verbs only choose pages to read.
///   dotnet fsi spikes/where-things-455/count.fsx <since> <out folder> [stories folder]     (build src/RPGGen.Eval first)
#load "../condition-sources-281/pages.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Pages

let since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let wanted (name: string) =
    name.StartsWith "2026" && String.CompareOrdinal(name, since) >= 0 && not (name.Contains "blind3" || name.Contains "-b3-")

/// The player's own saved stories: ids only may leave this folder.
let own =
    match fsi.CommandLineArgs |> Array.tryItem 3 with
    | None -> []
    | Some root ->
        [ for folder in Directory.GetDirectories root do
              let file = Path.Combine(folder, "pages.jsonl")

              if File.Exists file then
                  yield!
                      (Evolve.empty, File.ReadAllLines file |> Array.choose (Json.deserialize<Page> >> Result.toOption) |> List.ofArray |> List.sortBy _.Number)
                      ||> List.mapFold (fun world page ->
                          let rejected = page.Rejected |> List.map _.Op

                          { Run = "own"
                            Scenario = Path.GetFileName folder
                            Seed = 0
                            Page = page
                            Before = world
                            Accepted = page.Requested |> List.filter (fun op -> not (List.contains op rejected)) },
                          Evolve.fold world (Evolve.pageEvents page))
                      |> fst
                      |> List.filter (fun turn -> turn.Page.Number > 0) ]

let word pattern = Regex($@"\b(?:{pattern})\b", RegexOptions.IgnoreCase)

let taking =
    word @"pick(?:s|ing)? (?:\S+ ){0,6}?up|pick(?:s|ing)? up|tak(?:es?|ing)|grab\w*|pocket\w*|tuck\w*|stow\w*|gather\w*|collect\w*|retriev\w*|snatch\w*|scoop\w*|pull\w*|lift\w*|recover\w*|fetch\w*|pluck\w*|keep\w*|bag|bags|fish\w*|dig\w*|steal\w*|seiz\w*"

let puttingDown =
    word @"put\w*|set(?:s|ting)?|lay\w*|leav\w*|drop\w*|plac\w*|hid(?:e|es|ing)|bur(?:y|ies|ying)|rest(?:s|ing)?|prop\w*|lean\w*|stash\w*|discard\w*|abandon\w*|let(?:s|ting)? go|releas\w*|toss\w*|throw\w*|hurl\w*|fling\w*|hang\w*|wedg\w*|plant\w*|stick\w*|tie\w*|burn\w*"

let parts (text: string) = Regex.Split(text, @"[.;!?]|\band then\b|\bthen\b") |> Array.toList

let where (world: World) id =
    match world.Items.TryFind id with
    | None -> "gone"
    | Some item when item.Tags.Contains "destroyed" -> "destroyed"
    | Some item ->
        match World.keeperOf world item, item.Holder with
        | Some who, _ when List.contains who world.Party -> "hero:" + world.Characters[who].Name
        | Some who, _ -> "person:" + world.Characters[who].Name
        | None, InLocation place when place = world.PartyLocation -> "here"
        | None, InContainer _ -> "container"
        | None, _ -> "elsewhere"

let turns =
    load wanted @ own
    |> List.filter _.Page.Round.IsNone
    |> List.distinctBy (fun turn -> turn.Scenario, turn.Page.Narration, turn.Page.Beat)

let rows =
    [ for turn in turns do
          let after = Evolve.fold turn.Before (Evolve.pageEvents turn.Page)
          let said (verbs: Regex) item = parts turn.Page.Input |> List.exists (fun part -> verbs.IsMatch part && Cues.namesThing part item)
          let asked id = turn.Page.Requested |> List.filter (fun op -> (Json.serialize op).Contains($"\"{Id.item id}\"")) |> List.map Json.serialize
          let refused id = turn.Page.Rejected |> List.filter (fun one -> (Json.serialize one.Op).Contains($"\"{Id.item id}\"")) |> List.collect _.Errors

          for item in turn.Before.Items |> Map.toList |> List.map snd do
              let before = where turn.Before item.Id

              if (before = "here" || before = "container") && said taking item then
                  "take", turn, item, before, where after item.Id, asked item.Id, refused item.Id

              if before.StartsWith "hero" && said puttingDown item then
                  "put", turn, item, before, where after item.Id, asked item.Id, refused item.Id

          for event in turn.Page.Events do
              match event with
              | ItemCreated item when where after item.Id = "here" ->
                  (if said taking item then "new, player takes" else "new"), turn, item, "", "here", asked item.Id, refused item.Id
              | _ -> () ]

for source, some in turns |> List.groupBy (fun turn -> turn.Run = "own") do
    printfn "%s: %d pages off a fight" (if source then "own stories" else "eval runs") some.Length

    rows
    |> List.filter (fun (_, turn, _, _, _, _, _) -> (turn.Run = "own") = source)
    |> List.countBy (fun (kind, _, _, _, at, _, _) -> kind, at.Split(':')[0])
    |> List.sort
    |> List.iter (printfn "  %A")

File.WriteAllLines(
    Path.Combine(out, "rows.jsonl"),
    rows
    |> List.map (fun (kind, turn, item, before, at, asked, refused) ->
        Json.serialize
            {| Kind = kind
               Run = turn.Run
               Scenario = turn.Scenario
               Seed = turn.Seed
               Page = turn.Page.Number
               Item = Id.item item.Id
               Name = item.Name
               Before = before
               At = at
               Ops = asked
               Refused = refused
               All = turn.Page.Requested |> List.map Json.serialize
               Party = turn.Before.Party |> List.map (fun who -> turn.Before.Characters[who].Name)
               Actions = turn.Page.Actions |> List.map (fun action -> sprintf "%s [%s]" action.Intent ((sprintf "%A" action.Kind).Replace("\n", " ")))
               Rolls = turn.Page.Rolls |> List.map (sprintf "%A")
               Input = turn.Page.Input
               Beat = turn.Page.Beat
               Narration = turn.Page.Narration |})
)
