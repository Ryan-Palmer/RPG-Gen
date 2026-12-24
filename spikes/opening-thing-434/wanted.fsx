// #434, offline: the opening's event is about a thing the state does not have (a crate, a boat). What happens on pages 1 to 3
// when the player's words name it? One line per story and page to a file, for readers, and counts. No model.
// Usage, after `dotnet build src/RPGGen.Eval`: dotnet fsi spikes/opening-thing-434/wanted.fsx <runs folder> <out.jsonl>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

/// Words for one thing. A rough list, for finding cases only.
let kinds =
    [ "boat", "boat|skiff|gondola|rowboat|rowing boat|dinghy|barge|raft|punt|vessel|ship|sloop|cutter|launch"
      "wreck", "wreck|wreckage|hull"
      "box", "crate|chest|box|casket|coffer|strongbox|trunk"
      "barrel", "barrel|cask|keg"
      "bag", "sack|satchel|bag|pack|bundle|parcel|package|pouch"
      "cart", "cart|wagon|carriage|sledge"
      "bell", "bell"
      "chain", "chain|rope|net"
      "light", "lantern|lamp|torch"
      "paper", "letter|ledger|map|scroll|book|journal|note|page|parchment"
      "stone", "stone|slab|idol|statue|altar"
      "compass", "compass"
      "key", "key"
      "body", "body|corpse" ]
    |> List.map (fun (kind, words) -> kind, Regex($@"\b({words})(e?s)?\b", RegexOptions.IgnoreCase))

let kindsIn (text: string) = kinds |> List.filter (fun (_, words) -> words.IsMatch text) |> List.map fst |> Set.ofList
let has (kind: string) (text: string) = (kinds |> List.find (fst >> (=) kind) |> snd).IsMatch text

/// What the state has under a kind's words: things, places and people.
let held (world: World) (kind: string) =
    [ for item in world.Items.Values do
          if has kind item.Name then $"item: {item.Name}"
      for place in world.Locations.Values do
          if has kind place.Name then $"place: {place.Name}"
      for character in world.Characters.Values do
          if has kind character.Name then $"character: {character.Name}" ]

let stories =
    Saved.stories fsi.CommandLineArgs[1]
    |> Seq.toList
    |> List.choose (fun (run, story) ->
        match Saved.turns (run, story) with
        | first :: _ as turns when (List.head first.Earlier).Events |> List.exists _.IsArcDrafted ->
            let world = first.Before
            world.Arc |> Option.map (fun arc -> run, story, turns |> List.truncate 6, world, arc.Opening.Situation)
        | _ -> None)
    // A story played on from a copy has the same first pages.
    |> List.distinctBy (fun (_, _, turns, _, event) -> event, turns |> List.truncate 3 |> List.map _.Page.Narration)

/// A set's own line, played in many different openings, is not a player who answers this one.
let scripted =
    stories
    |> List.collect (fun (_, _, turns, _, event) -> turns |> List.map (fun turn -> turn.Page.Input, event))
    |> List.distinct
    |> List.countBy fst
    |> List.filter (snd >> (<) 1)
    |> List.map fst
    |> Set.ofList

/// A story whose first page's line was written for it: by a player that read the opening.
let played (turns: Saved.Turn list) = not (scripted.Contains turns.Head.Page.Input)

printfn $"{stories.Length} stories with an arc; {stories |> List.distinctBy (fun (_, _, turns, _, event) -> event, (List.head turns.Head.Earlier).Narration) |> List.length} different openings"

for day, own in stories |> List.filter (fun (_, _, turns, _, _) -> played turns) |> List.groupBy (fun (run, _, _, _, _) -> run.Substring(0, 8)) do
    printfn $"  first saved on {day}: {own.Length}"

let withThing =
    stories |> List.filter (fun (_, _, turns, _, _) -> played turns) |> List.filter (fun (_, _, _, _, event) -> not (kindsIn event).IsEmpty)

let missing =
    withThing
    |> List.map (fun (run, story, turns, world, event) ->
        run, story, turns, world, event, kindsIn event |> Set.filter (held world >> List.isEmpty))
    |> List.filter (fun (_, _, _, _, _, gone) -> not gone.IsEmpty)

printfn $"{stories |> List.filter (fun (_, _, turns, _, _) -> played turns) |> List.length} played by somebody who read the opening"
printfn $"{withThing.Length} of them with a thing word in the event; {missing.Length} where a kind of it is nowhere in the state"

let cases =
    [ for run, story, turns, world, event, gone in missing do
          for kind in gone do
              // The first page of the three on which the player's words name it.
              match turns |> List.truncate 3 |> List.tryFind (fun turn -> has kind turn.Page.Input) with
              | None -> ()
              | Some turn ->
                  {| Id = $"{run}/{story.Scenario}/{story.Seed}/p{turn.Page.Number}/{kind}"
                     Kind = kind
                     Event = event
                     Opening = (List.head turns.Head.Earlier).Narration
                     Between = turn.Earlier.Tail |> List.map (fun page -> $"> {page.Input}\n{page.Narration}")
                     Input = turn.Page.Input
                     Actions = turn.Page.Actions
                     Rolls = turn.Page.Rolls
                     Requested = turn.Page.Requested |> List.map (Json.serialize)
                     Rejected = turn.Page.Rejected
                     HeldBefore = held turn.Before kind
                     HeldAfter = held turn.After kind
                     HeldLater = (List.last turns).After |> fun last -> held last kind
                     NewItems = [ for item in turn.After.Items.Values do if not (turn.Before.Items.ContainsKey item.Id) then item.Name ]
                     Beat = turn.Page.Beat
                     Narration = turn.Page.Narration
                     Next = turns |> List.filter (fun later -> later.Page.Number > turn.Page.Number) |> List.truncate 2 |> List.map (fun later -> $"> {later.Page.Input}\n{later.Page.Narration}")
                     NextItems = [ for item in (List.last turns).After.Items.Values do if not (turn.After.Items.ContainsKey item.Id) then item.Name ] |} ]

let story (id: string) = id.Substring(0, id.IndexOf "/p")
let onPage (page: int) (id: string) = id.Contains $"/p{page}/"

File.WriteAllLines(fsi.CommandLineArgs[2], cases |> List.map Json.serialize)
printfn $"{cases.Length} cases where the player's words name it on pages 1 to 3, in {cases |> List.distinctBy (fun case -> story case.Id) |> List.length} stories"

for page in [ 1; 2; 3 ] do
    printfn $"  first named on page {page}: {cases |> List.filter (fun case -> onPage page case.Id) |> List.length}"

let outcome =
    cases
    |> List.countBy (fun case ->
        case.Kind,
        (if not case.HeldBefore.IsEmpty then "made before"
         elif not case.HeldAfter.IsEmpty then "made on this page"
         elif not case.HeldLater.IsEmpty then "made later"
         elif not case.Rejected.IsEmpty then "not made; an op refused"
         else "not made"))
    |> List.sort

for (kind, what), count in outcome do
    printfn $"  {kind}: {what}: {count}"
