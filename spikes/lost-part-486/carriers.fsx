// Who or what could take over an event that a death took (#486 part 2, docs/design/lost-part.md section 3). No model; prints counts and titles, no story's words.
#load "../refs.fsx"
open System.IO
open RPGGen.Core

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261217" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> $"{Path.GetFileName run} {story.Scenario}/{story.Seed}", List.ofSeq story.Pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun (_, pages) -> not pages.IsEmpty && pages.Head.Number = 0)
    |> Array.sortByDescending (fun (_, pages) -> pages.Length)
    |> Array.distinctBy (fun (_, pages) -> pages |> List.truncate 3 |> List.map _.Narration)
    |> Array.filter (fun (_, pages) -> (Evolve.ofPages pages).Arc.IsSome)

/// The living people and creatures, the things and the places that may take the event over: of the plan, or met.
let carriers (pages: Page list) (world: World) (beat: Beat) =
    let arc = world.Arc.Value
    let seen = PlayersView.seen pages "" world
    let inParty id = List.contains id world.Party
    let lies (item: Item) = World.keeperOf world item |> Option.forall (fun who -> not (inParty who)) && not (item.Tags.Contains "destroyed") && not (item.Tags.Contains "hidden")
    let able (who: Character) = who.Life <> Dead && who.Attitude <> Hostile && not (who.Tags.Contains "fled") && not (inParty who.Id)
    let dead = beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc) |> List.filter (StoryArc.gone world) |> List.choose StoryArc.entityOf
    let left =
        [ for item in world.Items.Values do
              match item.Holder with
              | HeldBy who when List.contains (EntityRef.Character who) dead && not (item.Tags.Contains "destroyed") -> "left", Item item.Id
              | _ -> () ]
    let people = [ for who in world.Characters.Values do if able who && PlayersView.showsCharacter seen who.Id then "person", Character who.Id ]
    let unmet = [ for entry in arc.Cast do if entry.Bound.IsNone && StoryArc.canAct entry.Kind then "unmet", EntityRef.Character(CharacterId entry.Name) ]
    let things = [ for entry in arc.Cast do match StoryArc.entityOf entry with Some(Item id) when world.Items.ContainsKey id && lies world.Items[id] -> "thing", Item id | _ -> () ]
    let place = StoryArc.placeNeed arc.Cast beat |> Option.map (fun entry -> "place", EntityRef.Location(LocationId entry.Name)) |> Option.toList
    left @ people @ unmet @ things @ place

let show name rows =
    let rows = List.ofSeq rows
    let count kind = rows |> List.filter (List.exists (fst >> (=) kind)) |> List.length
    printfn "%s: %d; with a person met %d, somebody of the plan not met %d, a thing %d, what the dead one had %d, the event's own place %d; with a person or a thing %d; with nothing %d" name rows.Length (count "person") (count "unmet") (count "thing") (count "left") (count "place") (rows |> List.filter (List.exists (fun (kind, _) -> kind <> "place" && kind <> "unmet")) |> List.length) (rows |> List.filter List.isEmpty |> List.length)

let saved =
    [ for _, pages in stories do
          for index, (before, after) in Pacing.worldsOf pages |> List.pairwise |> List.indexed do
              match before.Arc, after.Arc with
              | Some was, Some now ->
                  for beat in now.Beats do
                      if beat.Lost.IsSome && StoryArc.tryBeat beat.Key was |> Option.forall (fun beat -> beat.Lost.IsNone) then
                          carriers (List.truncate (index + 2) pages) after beat
              | _ -> () ]
show "saved losses" saved

/// One planted death a story: the first page on which somebody whom a waiting event of the act in play needs has been met.
let planted =
    [ for name, pages in stories do
          let worlds = Pacing.worldsOf pages
          let found =
              List.indexed worlds
              |> List.tryPick (fun (index, world) ->
                  world.Arc |> Option.bind (fun arc -> StoryArc.current arc |> Option.bind (fun act ->
                      StoryArc.beatsOf act.Number arc |> List.filter (fun beat -> StoryArc.waiting beat && not beat.Routes.IsEmpty)
                      |> List.tryPick (fun beat ->
                          beat.Needs |> List.tryPick (fun key ->
                              match StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf with
                              | Some(Character id) when world.Characters.ContainsKey id && world.Characters[id].Life <> Dead && not (List.contains id world.Party) ->
                                  let world = Evolve.fold world [ LifeChanged(id, Dead) ]
                                  Some(index, carriers (List.truncate (index + 1) pages) world beat)
                              | _ -> None)))))
          match found with
          | Some(page, list) -> worlds.Head.Bible.Title, name, page, list
          | None -> () ]
let samples = [ for title, group in stories |> Seq.countBy (fun (_, pages) -> (Evolve.ofPages pages).Bible.Title) do if group > 100 then title ]
printfn "titles told more than 100 times: %d; all titles %d" samples.Length (stories |> Seq.distinctBy (fun (_, pages) -> (Evolve.ofPages pages).Bible.Title) |> Seq.length)
show "planted, all stories" (planted |> List.map (fun (_, _, _, list) -> list))
let other = planted |> List.filter (fun (title, _, _, _) -> not (List.contains title samples)) |> List.distinctBy (fun (title, _, _, _) -> title)
show "planted, one for each world told seldom" (other |> List.map (fun (_, _, _, list) -> list))
printfn "of these on the opening page %d" (other |> List.filter (fun (_, _, page, _) -> page = 0) |> List.length)
for run, group in other |> List.groupBy (fun (_, name, _, _) -> (name.Split ' ')[0]) |> List.sortByDescending (snd >> List.length) |> List.truncate 25 do printfn "  %3d worlds %s" group.Length run
