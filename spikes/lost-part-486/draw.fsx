// The 36 planted deaths of docs/design/lost-part.md (run C) and who could take each event over, by section 3's seats. No model; prints counts, and with
// "write" the list of cases (run, story, page, event, who dies): no story's words.
//   dotnet fsi spikes/lost-part-486/draw.fsx [write]
#load "../refs.fsx"
open System
open System.IO
open System.Security.Cryptography
open RPGGen.Core

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261217" && Path.GetFileName run < "20261228" && not (run.Contains "campaign") && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> Path.GetFileName run, $"{story.Scenario}/{story.Seed}", List.ofSeq story.Pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun (_, _, pages) -> not pages.IsEmpty && pages.Head.Number = 0)
    |> Array.sortByDescending (fun (_, _, pages) -> pages.Length)
    |> Array.distinctBy (fun (_, _, pages) -> pages |> List.truncate 3 |> List.map _.Narration)
    |> Array.filter (fun (_, _, pages) -> (Evolve.ofPages pages).Arc.IsSome)

let hash (text: string) = SHA256.HashData(Text.Encoding.UTF8.GetBytes text) |> Convert.ToHexString

let carriers (pages: Page list) (world: World) (beat: Beat) =
    let arc = world.Arc.Value
    let seen = PlayersView.seen pages "" world
    let inParty id = List.contains id world.Party
    let whole (item: Item) = not (item.Tags.Contains "destroyed") && not (item.Tags.Contains "hidden")
    let free (item: Item) = whole item && World.keeperOf world item |> Option.forall (inParty >> not)
    // Whoever is behind the act does not give it away.
    let owner = StoryArc.current arc |> Option.bind _.Front.Owner
    let behind = owner |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.bind StoryArc.entityOf
    let able (who: Character) = who.Kind = NonPlayer && who.Life <> Dead && who.Attitude <> Hostile && not (who.Tags.Contains "fled") && not (inParty who.Id) && Some(Character who.Id) <> behind
    let dead = beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc) |> List.filter (StoryArc.gone world) |> List.choose StoryArc.entityOf
    let held = [ for item in world.Items.Values do match item.Holder with HeldBy who when List.contains (Character who) dead && whole item -> item | _ -> () ]
    let left = held |> List.filter (fun item -> not item.Kind.IsWeapon && not item.Kind.IsArmor) |> List.truncate 1
    let met = [ for who in world.Characters.Values do if able who && PlayersView.showsCharacter seen who.Id then who.Id ] |> List.truncate 2
    let things = [ for entry in arc.Cast do match StoryArc.entityOf entry with Some(Item id) when world.Items.ContainsKey id && free world.Items[id] && not (List.exists (fun (item: Item) -> item.Id = id) held) -> id | _ -> () ] |> List.truncate 1
    let place = StoryArc.placeNeed arc.Cast beat |> Option.toList
    let room = 6 - left.Length - met.Length - things.Length - place.Length
    let unmet = [ for entry in arc.Cast do if entry.Bound.IsNone && StoryArc.canAct entry.Kind && Some entry.Key <> owner then entry.Key ] |> List.truncate room
    held.Length, [ left.Length; met.Length; things.Length; place.Length; unmet.Length ]

let show name (rows: (int * int list) list) =
    let having index = rows |> List.filter (fun (_, seats) -> seats[index] > 0) |> List.length
    let sizes = rows |> List.map (snd >> List.sum)
    printfn "%s: %d; the dead one had anything %d, other than weapons and armour %d; somebody met %d; a thing of the plan %d; the event's place %d; somebody not met %d; choices %d to %d, one only %d, none %d" name rows.Length (rows |> List.filter (fun (held, _) -> held > 0) |> List.length) (having 0) (having 1) (having 2) (having 3) (having 4) (List.min sizes) (List.max sizes) (sizes |> List.filter ((=) 1) |> List.length) (sizes |> List.filter ((=) 0) |> List.length)

let losses =
    [ for run, key, pages in stories do
          for index, (before, after) in Pacing.worldsOf pages |> List.pairwise |> List.indexed do
              match before.Arc, after.Arc with
              | Some was, Some now ->
                  for beat in now.Beats do
                      if beat.Lost.IsSome && StoryArc.tryBeat beat.Key was |> Option.forall (fun beat -> beat.Lost.IsNone) then
                          let act = StoryArc.current now |> Option.map _.Number
                          (run, key), Some beat.Act = act, carriers (List.truncate (index + 2) pages) after beat
              | _ -> () ]
show "saved losses" (losses |> List.map (fun (_, _, row) -> row))
printfn "of the act in play %d; stories %d" (losses |> List.filter (fun (_, now, _) -> now) |> List.length) (losses |> List.distinctBy (fun (name, _, _) -> name) |> List.length)

/// Everybody whose death on this page would take a waiting event of the act in play, at a turn page from `first` on.
let deaths first (run, key, pages: Page list) =
    [ for index, world in Pacing.worldsOf pages |> List.indexed do
          if index >= first && world.Combat.IsNone && pages[index].Round.IsNone then
              match world.Arc with
              | Some arc when arc.Closed.IsNone ->
                  match StoryArc.current arc with
                  | Some act ->
                      for beat in StoryArc.beatsOf act.Number arc do
                          if StoryArc.waiting beat && act.Detailed then
                              for entry in beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc) do
                                  match StoryArc.entityOf entry with
                                  | Some(Character id) when world.Characters.ContainsKey id && world.Characters[id].Life <> Dead && not (List.contains id world.Party) ->
                                      let after = Evolve.fold world [ LifeChanged(id, Dead) ]
                                      {| Run = run; Story = key; Page = index; Beat = StoryArc.beatKey beat.Key; Dies = Id.character id; Creature = entry.Kind = CastCreature; Title = world.Bible.Title; Row = carriers (List.truncate (index + 1) pages) after beat |}
                                  | _ -> ()
                  | None -> ()
              | _ -> () ]

let withLoss = losses |> List.map (fun (name, _, _) -> name) |> Set.ofList
let clean = stories |> Array.filter (fun (run, key, _) -> not (withLoss.Contains(run, key))) |> List.ofArray
let titles = clean |> List.countBy (fun (_, _, pages) -> (Evolve.ofPages pages).Bible.Title)
let samples = titles |> List.filter (snd >> (<) 100) |> List.map fst
let isSample (_, _, pages: Page list) = List.contains (Evolve.ofPages pages).Bible.Title samples
let pick (group: {| Run: string; Story: string; Page: int; Beat: string; Dies: string; Creature: bool; Title: string; Row: int * int list |} list) = group |> List.sortBy (fun one -> hash $"486 {one.Run} {one.Story} {one.Page} {one.Beat} {one.Dies}")

let seldom = clean |> List.filter (isSample >> not) |> List.collect (deaths 0) |> pick |> List.distinctBy _.Title |> List.truncate 12
let fromSamples =
    let all = clean |> List.filter isSample |> List.collect (deaths 3) |> pick
    printfn "possible deaths in the sample worlds from page 3: %d in %d stories, of creatures %d" all.Length (all |> List.distinctBy (fun one -> one.Run, one.Story) |> List.length) (all |> List.filter _.Creature |> List.length)
    let half creature taken = all |> List.filter (fun one -> one.Creature = creature && not (List.contains one.Run taken)) |> List.distinctBy _.Run |> List.truncate 12
    let creatures = half true []
    creatures @ half false (creatures |> List.map _.Run)
show "run C, worlds told seldom" (seldom |> List.map _.Row)
show "run C, sample worlds" (fromSamples |> List.map _.Row)
printfn "creatures: %d of %d and %d of %d; titles %A" (seldom |> List.filter _.Creature |> List.length) seldom.Length (fromSamples |> List.filter _.Creature |> List.length) fromSamples.Length (fromSamples |> List.countBy _.Title |> List.map snd)
if fsi.CommandLineArgs |> Array.contains "write" then
    File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, "cases.tsv"), [ for one in seldom @ fromSamples -> String.Join('\t', [ one.Run; one.Story; string one.Page; one.Beat; one.Dies ]) ])
