// #223 offline (no model): the arc draft's checks over every saved arc. Runs keep only the arc, never the raw draft, so
// each saved arc is turned back into the draft that makes it and checked again, against the world it was drafted in:
//   same     as it is: must be kept and make the same arc
//   member   with a party member in the cast, needed and owning a front: must be kept; the same arc but for that owner
//   wants    with an empty front's wants: must be kept
//   empty    with an empty question: must be refused
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/sequel-books-223/drafts.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let nameOf (cast: CastEntry list) (key: CastKey) =
    cast |> List.find (fun entry -> entry.Key = key) |> _.Name

let castDraft (entry: CastEntry) : ArcDraft.Cast =
    { Name = entry.Name
      Kind =
        match entry.Kind with
        | CastPerson -> ArcDraft.Person
        | CastPlace -> ArcDraft.Place
        | CastThing -> ArcDraft.Thing
      Role = entry.Role
      Wants = entry.Wants |> Option.defaultValue ""
      Safety = if entry.Safe then ArcDraft.Safe else ArcDraft.Dangerous
      Hub = ArcDraft.NotHub }

let spineOf (arc: Arc) : ArcDraft.Spine =
    { Throughline = arc.Throughline
      Ending = arc.Ending
      Cast = arc.Cast |> List.tail |> List.map castDraft
      Opening =
        { Situation = arc.Opening.Situation
          Present = arc.Opening.Present |> List.map (nameOf arc.Cast) }
      Acts =
        arc.Acts
        |> List.map (fun act ->
            let turn = arc.Beats |> List.find (fun beat -> beat.Act = act.Number && beat.Turn)

            { Question = act.Question
              Front =
                { Name = act.Front.Name
                  Owner = act.Front.Owner |> Option.map (nameOf arc.Cast) |> Option.defaultValue StoryArc.nobody
                  Wants = act.Front.Wants
                  Steps = act.Front.Steps
                  Pace = act.Front.Pace }
              TurningPoint =
                { What = turn.What
                  Lead = turn.Lead
                  Needs = turn.Needs |> List.map (nameOf arc.Cast) } }) }

/// The arc by names: the saved one's keys may have gaps, since extras nothing uses were dropped after the draft.
let byName (arc: Arc) =
    let name = nameOf arc.Cast

    arc.Throughline,
    arc.Ending,
    (arc.Opening.Situation, arc.Opening.Present |> List.map name),
    arc.Acts |> List.map (fun act -> act.Number, act.Question, act.Began, { act.Front with Owner = None }, act.Front.Owner |> Option.map name),
    arc.Beats |> List.map (fun beat -> beat.Key, beat.Act, beat.What, beat.Lead, beat.Turn, beat.Needs |> List.map name),
    arc.Cast |> List.map (fun entry -> entry.Kind, entry.Name, entry.Role, entry.Wants, entry.Bound, entry.Safe)

/// Each arc a story drafted, with the world before it and the page number.
let drafts (pages: Page list) =
    pages
    |> List.collect (fun page -> Evolve.pageEvents page |> List.map (fun event -> page.Number, event))
    |> List.fold
        (fun (world, found) (number, event) ->
            let found =
                match event with
                | ArcDrafted arc when arc.Closed.IsNone -> (world, number, arc) :: found
                | _ -> found

            Evolve.fold world [ event ], found)
        (Evolve.empty, [])
    |> snd

let check (world: World, page: int, arc: Arc) =
    let start =
        match arc.Cast.Head.Bound with
        | Some(EntityRef.Location start, _) -> start
        | _ -> world.PartyLocation

    let make spine = StoryArc.ofSpine world start page spine
    let spine = spineOf arc
    let member' = world.Characters[world.Party.Head].Name

    let acts change = { spine with Acts = change spine.Acts.Head :: spine.Acts.Tail }

    let withMember =
        { acts (fun act ->
              { act with
                  Front = { act.Front with Owner = member' }
                  TurningPoint = { act.TurningPoint with Needs = act.TurningPoint.Needs @ [ member' ] } }) with
            Cast =
                spine.Cast
                @ [ { Name = member'
                      Kind = ArcDraft.Person
                      Role = "a hero"
                      Wants = ""
                      Safety = ArcDraft.Dangerous
                      Hub = ArcDraft.NotHub } ] }

    let unowned =
        { arc with
            Acts = { arc.Acts.Head with Front = { arc.Acts.Head.Front with Owner = None } } :: arc.Acts.Tail }

    let makes expected spine =
        match make spine with
        | Ok made -> byName made = byName expected
        | Error _ -> false

    [ "same", makes arc spine
      "member", makes unowned withMember
      "wants", (make (acts (fun act -> { act with Front = { act.Front with Wants = "" } }))).IsOk
      "empty", (make (acts (fun act -> { act with Question = "" }))).IsError ]

let results =
    [ for folder in fsi.CommandLineArgs |> Array.skip 1 do
          match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
          | Error error -> eprintfn $"{error}"
          | Ok stories ->
              for scenario, seed, pages in stories do
                  for draft in drafts pages do
                      for case, held in check draft do
                          if not held then
                              printfn $"FAILS {case}: {Path.GetFileName folder}/{scenario}/{seed}"

                          case, held ]

for case, held in results |> List.groupBy fst do
    printfn $"{case}: {held |> List.filter snd |> List.length} of {held.Length}"
