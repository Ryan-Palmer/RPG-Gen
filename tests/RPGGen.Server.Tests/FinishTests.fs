/// Can every act still come to its end, whatever becomes of what it needs (no model, Core's own rules)? A plan's world is
/// spoiled in the worst ways, then a party that goes everywhere takes each event that the rules give, with the code that
/// runs after a page between. For saved stories and the player's own files: `spikes/no-dead-ends/walk.fsx`.
module RPGGen.Server.Tests.FinishTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// The world with the whole party at a place.
let stand (place: LocationId) (world: World) = Evolve.fold world [ PartyMoved(place, world.Party) ]

/// Every place the party can walk to. A shut way counts once the party, standing at an end, sees it open.
let reachable (world: World) =
    let rec spread (world: World) (seen: Set<LocationId>) (todo: LocationId list) =
        match todo with
        | [] -> seen
        | place :: rest ->
            let world = Evolve.fold world (ShutWays.opened (stand place world))

            let next =
                match world.Locations.TryFind place with
                | Some location ->
                    location.Exits
                    |> List.map _.To
                    |> List.filter (fun toward ->
                        world.Locations.ContainsKey toward
                        && not (seen.Contains toward)
                        && (World.shutBetween world place toward).IsNone)
                | None -> []

            spread world (Set.union seen (Set.ofList next)) (next @ rest)

    spread world (Set.singleton world.PartyLocation) [ world.PartyLocation ]

/// How far the party goes to get what an event or a shut way waits for.
[<RequireQualifiedAccess>]
type Party =
    /// They pick up what lies in a place they can walk to, and no more.
    | PicksUp
    /// Also they get it from whoever holds it, wherever they can walk to: bought back, asked for, taken or looted, which
    /// is the player's doing and, but for a purchase, the model's to allow.
    | GetsIt

let private fetched (party: Party) (world: World) : Event list =
    match
        world.Arc |> Option.bind (fun arc -> StoryArc.current arc |> Option.map (fun act -> arc, act)), world.Party
    with
    | Some(arc, act), hero :: _ ->
        let places = reachable world

        let waited =
            StoryArc.beatsOf act.Number arc
            |> List.filter StoryArc.waiting
            |> List.collect (fun beat -> beat.Waits |> Option.defaultValue [])
            |> List.choose (fun key -> StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf)

        let openers =
            world.Shut
            |> List.choose (fun way ->
                match way.Until with
                | Opener.Held id -> Some(EntityRef.Item id)
                | _ -> None)

        waited @ openers
        |> List.distinct
        |> List.choose (function
            | EntityRef.Item id ->
                world.Items.TryFind id
                |> Option.filter (fun item -> not (item.Tags.Contains "destroyed"))
                |> Option.bind (fun item ->
                    match item.Holder with
                    | InLocation place when places.Contains place -> Some(ItemTransferred(id, HeldBy hero))
                    | HeldBy who when
                        party = Party.GetsIt
                        && not (List.contains who world.Party)
                        && world.Characters.TryFind who |> Option.exists (fun one -> places.Contains one.Location)
                        ->
                        Some(ItemTransferred(id, HeldBy hero))
                    | _ -> None)
            | _ -> None)
    | _ -> []

let private needed (arc: Arc) (act: int) =
    StoryArc.beatsOf act arc
    |> List.filter StoryArc.waiting
    |> List.collect _.Needs
    |> List.distinct
    |> List.choose (fun key -> StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf)

let private elsewhere (world: World) = world.Locations.Keys |> Seq.filter ((<>) world.PartyLocation) |> Seq.tryLast

/// The bad turns a story can take, each as events on the world.
let spoils (world: World) (arc: Arc) (act: int) : (string * Event list) list =
    let entities = needed arc act

    let people =
        entities
        |> List.choose (function
            | EntityRef.Character id -> Some id
            | _ -> None)

    let things =
        entities
        |> List.choose (function
            | EntityRef.Item id -> Some id
            | _ -> None)

    let other =
        world.Characters.Values
        |> Seq.tryFind (fun person ->
            not (List.contains person.Id world.Party)
            && person.Life = Alive
            && not (List.contains person.Id people))

    [ "nothing spoiled", []
      "needed people dead", [ for id in people -> LifeChanged(id, Dead) ]
      "needed things destroyed", [ for id in things -> ItemDestroyed(id, "burnt") ]
      "needed people turned enemy and sent away",
      [ for id in people do
            AttitudeChanged(id, Hostile)

            match elsewhere world with
            | Some place -> CharacterMoved(id, place)
            | None -> () ]
      "needed things sold or given away",
      [ match other with
        | Some holder -> for id in things -> ItemTransferred(id, HeldBy holder.Id)
        | None -> () ]
      "needed things left lying far off",
      [ match elsewhere world with
        | Some place -> for id in things -> ItemTransferred(id, InLocation place)
        | None -> () ]
      "needed things on a dead body",
      [ match other with
        | Some holder ->
            yield LifeChanged(holder.Id, Dead)

            for id in things -> ItemTransferred(id, HeldBy holder.Id)
        | None -> () ] ]

let private turnPages = [ 1 .. 1 + NewTurn.patience + 1 ]

/// What code does after a turn page to events that can happen no more.
let private tidy (party: Party) (world: World) =
    match world.Arc with
    | None -> world
    | Some _ ->
        let world = Evolve.fold world [ for beat in StoryArc.lost world -> BeatGone(beat.Key, 1) ]
        let world = Evolve.fold world (NewTurn.after world)
        let world = Evolve.fold world (NewTurn.ended world 1)
        let world = Evolve.fold world (NewTurn.takenOver world turnPages)
        let world = Evolve.fold world (fetched party world)
        Evolve.fold world (ShutWays.opened world)

/// Every event that can happen next, wherever the party can go, each as the world after it.
let nextEvents (world: World) : World list =
    let arc = world.Arc.Value
    let places = reachable world |> Set.toList

    let after (there: World) (beat: Beat) = Evolve.fold there (StoryArc.reached there.Arc.Value 1 beat)

    let atPlaces =
        [ for place in places do
              let there = stand place world
              let there = Evolve.fold there (ShutWays.opened there)

              for beat in StoryArc.atParty there -> beat.Key, after there beat ]

    // An event with no place happens where the page tells it: the party stands with all it needs, or code pushes it at
    // them outside a safe place (§7). One whose place is not made yet: the map has it from the act's start.
    let elsewhereTold =
        match StoryArc.current arc with
        | None -> []
        | Some act ->
            let waiting = StoryArc.beatsOf act.Number arc |> List.filter StoryArc.waiting

            let coming =
                if StoryArc.turnInReach world act.Number arc then
                    waiting
                else
                    waiting |> List.filter (fun beat -> not beat.Turn)

            let allHere (beat: Beat) (there: World) =
                beat.Needs
                |> List.choose (fun key -> StoryArc.tryCast key arc)
                |> List.forall (fun entry -> entry.Bound.IsNone || StoryArc.present there entry)

            let pushed = places |> List.exists (fun place -> not (StoryArc.isSafe (stand place world)))

            [ for beat in coming do
                  match StoryArc.placeNeed arc.Cast beat with
                  | Some place when
                      place.Bound.IsNone
                      // What it waits for must be somewhere the party can have it.
                      && beat.Waits
                         |> Option.defaultValue []
                         |> List.choose (fun key -> StoryArc.tryCast key arc)
                         |> List.forall (fun entry ->
                             places |> List.exists (fun at -> StoryArc.present (stand at world) entry))
                      ->
                      beat.Key, after world beat
                  | Some _ -> ()
                  | None ->
                      match places |> List.map (fun place -> stand place world) |> List.tryFind (allHere beat) with
                      | Some there -> beat.Key, after there beat
                      | None when pushed -> beat.Key, after world beat
                      | None -> () ]

    atPlaces @ elsewhereTold |> List.distinctBy fst |> List.map snd

/// Why the act cannot end.
let why (world: World) =
    let arc = world.Arc.Value

    match StoryArc.current arc with
    | None -> "no act in play"
    | Some act ->
        let places = reachable world

        StoryArc.beatsOf act.Number arc
        |> List.map (fun beat ->
            let kind = if beat.Turn then "big" else "small"

            let state =
                if beat.Reached.IsSome then
                    "happened"
                elif beat.Lost.IsSome then
                    "lost"
                else
                    let place =
                        match StoryArc.placeNeed arc.Cast beat with
                        | None -> "no place"
                        | Some entry ->
                            match StoryArc.placeOf arc beat with
                            | None -> "place not made"
                            | Some id when places.Contains id -> "place reachable"
                            | Some _ -> "place out of reach"

                    let absent =
                        beat.Waits
                        |> Option.defaultValue []
                        |> List.choose (fun key -> StoryArc.tryCast key arc)
                        |> List.map (fun entry ->
                            match StoryArc.entityOf entry with
                            | Some(Item id) ->
                                match world.Items.TryFind id with
                                | Some item -> $"thing held {item.Holder.GetType().Name}"
                                | None -> "thing unknown"
                            | Some(Character _) -> "person"
                            | _ -> "not made")

                    let waits = String.concat "," absent
                    $"waiting, {place}, waits [{waits}]"

            $"{kind} {state}")
        |> String.concat "; "

let private number (world: World) = world.Arc |> Option.bind StoryArc.current |> Option.map _.Number

let private over (act: int) (world: World) = number world <> Some act || StoryArc.closing world

/// The act in play, to its end. None: it ends. Some: where it stops, and why.
let private finish (party: Party) (world: World) : string option =
    let act = number world

    let rec go (steps: int) (world: World) =
        let world = tidy party world

        if over act.Value world then
            None
        elif steps > 60 then
            Some("never ends: " + why world)
        else
            match nextEvents world with
            | next :: _ -> go (steps + 1) next
            | [] -> Some(why world)

    if act.IsNone then None else go 0 world

/// The act as it can stand on the way to its end: after any of its events, in any order the rules allow.
let private prefixes (party: Party) (act: int) (start: World) : World list =
    let key (world: World) =
        world.Arc.Value.Beats
        |> List.choose (fun beat -> if beat.Reached.IsSome then Some beat.Key else None)
        |> Set.ofList

    let rec spread (seen: Set<Set<BeatKey>>) (found: World list) (todo: World list) =
        match todo with
        | [] -> List.rev found
        | world :: rest ->
            let world = tidy party world

            if seen.Contains(key world) || over act world then
                spread seen found rest
            else
                spread (seen.Add(key world)) (world :: found) (nextEvents world @ rest)

    spread Set.empty [] [ start ]

type Found =
    { Story: string
      Act: int
      Spoil: string
      Why: string
      FromFile: bool }

/// Every spoil of every act from here on, after every event of it: an act that ends is followed by the next, as far as the
/// plan is written.
let walk (party: Party) (story: string) (world: World) : Found list =
    let rec acts (world: World) =
        match world.Arc with
        | Some arc when arc.Closed.IsNone ->
            match StoryArc.current arc with
            | Some act when act.Detailed ->
                let found =
                    [ for state in prefixes party act.Number world do
                          for spoil, events in spoils state state.Arc.Value act.Number do
                              match finish party (Evolve.fold state events) with
                              | Some why ->
                                  { Story = story
                                    Act = act.Number
                                    Spoil = spoil
                                    Why = why
                                    FromFile = StoryArc.fromFile arc }
                              | None -> () ]
                    |> List.distinctBy _.Spoil

                // On to the next act, unspoiled.
                let rec unspoiled (steps: int) (world: World) =
                    let world = tidy party world

                    if not (over act.Number world) && steps < 60 then
                        match nextEvents world with
                        | next :: _ -> unspoiled (steps + 1) next
                        | [] -> None
                    else
                        Some world

                found
                @ (match unspoiled 0 world with
                   | Some next when number next <> Some act.Number -> acts next
                   | _ -> [])
            | _ -> []
        | _ -> []

    acts world

[<Tests>]
let tests =
    let campaigns () =
        let campaigns, unread =
            CampaignStore.all [ Path.Combine(RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__), "campaigns") ]

        Expect.isEmpty unread "every campaign of ours reads"
        Expect.isNonEmpty campaigns "there is one to walk"
        [ for ready in campaigns -> Evolve.fold Evolve.empty ready.Events ]

    let told (found: Found list) = [ for one in found -> $"act {one.Act}, {one.Spoil}: {one.Why}" ]

    testList
        "every act can end"
        [ test "each act of our campaigns, after any of its events, whatever becomes of what it needs" {
              for world in campaigns () do
                  Expect.isEmpty (told (walk Party.GetsIt "ours" world)) "no act is left that cannot end"
          }

          // What the party does not get for themselves can hold an act: in our files, nothing but a thing in somebody's hands.
          // (A file may also make an event wait for a person, which this walk does not bring: it would fail here.)
          test "only a thing that somebody else holds waits for the party to get it" {
              for world in campaigns () do
                  for one in walk Party.PicksUp "ours" world do
                      Expect.stringContains one.Why "waits [thing held HeldBy]" "stopped for that alone"
          } ]
