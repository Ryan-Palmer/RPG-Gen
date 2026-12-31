/// Every way to start a story (#594): what must be true of the world that comes out, beyond Core's invariants. Shared by the
/// tests, for what is in the repo, and by `spikes/starts-594/private.fsx`, for the player's own files.
module RPGGen.Server.Tests.Starts

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server
open RPGGen.Tests

/// The places that can be walked to from here, by ways open or shut (`Campaign.opening` looks at what opens the shut ones).
let private reached (world: World) (from: LocationId) : Set<LocationId> =
    let rec walk (found: Set<LocationId>) =
        let next =
            found
            |> Seq.choose world.Locations.TryFind
            |> Seq.collect _.Exits
            |> Seq.map _.To
            |> Set.ofSeq
            |> Set.union found

        if next = found then found else walk next

    walk (Set.singleton from)

let private mapFaults (world: World) : string list =
    let reached = reached world world.PartyLocation
    let onLand = World.regionOf world.PartyLocation world

    [ if world.Locations[world.PartyLocation].Exits.IsEmpty then
          "no way leads out of the first place"
      for place in world.Locations.Values do
          if place.Description.Trim() = "" || place.Visual.Trim() = "" then
              $"place {place.Name} has no description or no look"

          for exit in place.Exits do
              match world.Locations.TryFind exit.To with
              | None -> $"a way from {place.Name} leads nowhere"
              | Some there when there.Exits |> List.forall (fun back -> back.To <> place.Id) ->
                  $"no way back from {there.Name} to {place.Name}"
              | Some _ -> ()

          let isOfAnotherLand =
              World.regionOf place.Id world |> Option.map _.Name <> (onLand |> Option.map _.Name)

          if not (reached.Contains place.Id) && not isOfAnotherLand then
              $"{place.Name} cannot be reached"
      for name, count in world.Locations.Values |> Seq.countBy (fun place -> Slug.ofName place.Name) do
          if count > 1 then
              $"{count} places are called {name}"
      for way in world.Ways do
          if not (world.Locations.ContainsKey way.One && world.Locations.ContainsKey way.Other) || way.Miles < 1 then
              "a road of days without its two ends or its length"
      if world.Weather.Trim() = "" then
          "no weather" ]

let private wears (training: Srd.ArmorTraining) (category: Srd.ArmorCategory) =
    match training, category with
    | Srd.AllArmorAndShields, _ -> true
    | Srd.LightMediumAndShields, Srd.ArmorCategory.Heavy -> false
    | Srd.LightMediumAndShields, _ -> true
    | Srd.LightAndShields, (Srd.ArmorCategory.Light | Srd.ArmorCategory.Shield) -> true
    | Srd.LightArmor, Srd.ArmorCategory.Light -> true
    | _ -> false

let private wields (training: Srd.WeaponTraining) (weapon: Srd.WeaponData) =
    not weapon.Martial
    || match training with
       | Srd.SimpleOnly -> false
       | Srd.SimpleAndMartial -> true
       | Srd.SimpleAndMartialWith properties ->
           properties |> List.exists (fun one -> List.contains one weapon.Properties)

/// What a score costs of the 27 points (SRD 5.2.1, "Generate Your Scores").
let private cost (score: int) =
    match score with
    | 15 -> Some 9
    | 14 -> Some 7
    | _ when score >= 8 && score <= 13 -> Some(score - 8)
    | _ -> None

/// Scores that a new hero can have: the Standard Array or 27 points, then a background's +2 and +1, or +1 to three.
let private canBe (scores: int list) =
    let places = [ 0..5 ]

    let raised =
        [ for first in places do
              for second in places do
                  if first <> second then
                      [ first, 2; second, 1 ]

                  for third in places do
                      if first < second && second < third then
                          [ first, 1; second, 1; third, 1 ] ]

    raised
    |> List.exists (fun raises ->
        let bought =
            raises
            |> List.fold
                (fun scores (place, amount) -> List.updateAt place (List.item place scores - amount) scores)
                scores

        let costs = bought |> List.map cost
        List.forall Option.isSome costs && List.sum (List.choose id costs) <= 27)

/// What does not fit a hero of level 1 of their class, by the SRD's tables.
let private heroFaults (world: World) (hero: Character) : string list =
    let own = world.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy hero.Id) |> Seq.toList

    let scores =
        [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ]
        |> List.map (Sheet.score hero.Abilities)

    [ match hero.Class |> Option.bind Srd.tryClass with
      | None -> "has no class of the rules"
      | Some data ->
          let hp = max 1 (data.HitDie + Rules.modifier hero.Abilities.Con)

          if hero.Level <> 1 || hero.HitDie <> data.HitDie || hero.Hp <> { Current = hp; Max = hp; Temp = 0 } then
              $"level {hero.Level} with {hero.Hp.Current} of {hero.Hp.Max} hit points, not {hp}"

          if hero.SaveProficiencies <> Set.ofList data.Saves || hero.SkillProficiencies.Count <> data.SkillCount then
              "saves or skills that are not the class's"

          if hero.Expertise.Count <> Creation.expertiseCount data.Key then
              $"{hero.Expertise.Count} skills with Expertise"

          for item in own do
              match item.Kind with
              | Weapon key ->
                  match Srd.tryWeapon key with
                  | None -> $"{item.Name} is no weapon of the rules ({key})"
                  | Some weapon when not (wields data.Weapons weapon) -> $"no training with {item.Name}"
                  | Some _ -> ()
              | Armor key ->
                  match Srd.tryArmor key with
                  | None -> $"{item.Name} is no armour of the rules ({key})"
                  | Some armor when not (wears data.Armor armor.Category) -> $"no training with {item.Name}"
                  | Some armor when armor.StrengthNeeded |> Option.exists (fun need -> hero.Abilities.Str < need) ->
                      $"not strong enough for {item.Name}"
                  | Some _ -> ()
              | _ -> ()

          let inHand =
              own
              |> List.choose (fun item ->
                  match item.Kind with
                  | Weapon key when hero.Equipped.Contains item.Id -> Srd.tryWeapon key
                  | _ -> None)

          let holdsShield =
              own |> List.exists (fun item -> item.Kind = Armor "shield" && hero.Equipped.Contains item.Id)

          if inHand.IsEmpty then
              "no weapon in hand"

          if holdsShield && inHand |> List.exists (fun weapon -> List.contains "two-handed" weapon.Properties) then
              "a shield and a two-handed weapon"

          match Spells.tryCasting data.Key, hero.Spells with
          | None, None -> ()
          | None, Some _ -> "spells, for a class with none"
          | Some _, None -> "no spells, for a class that casts"
          | Some casting, Some spells ->
              let always =
                  Spells.alwaysPrepared
                  |> Map.tryFind data.Key
                  |> Option.defaultValue []
                  |> List.filter (fst >> (=) 1)
                  |> List.length

              let cantrips, levelled =
                  spells |> Seq.choose Spells.tryFind |> Seq.toList |> List.partition (fun spell -> spell.Level = 0)

              if cantrips.Length + levelled.Length <> spells.Count then
                  "a spell that the rules do not have"

              if cantrips.Length <> casting.Cantrips[0] || levelled.Length <> casting.Prepared[0] + always then
                  $"{cantrips.Length} cantrips and {levelled.Length} spells"

              if levelled |> List.exists (fun spell -> spell.Level > 1) then
                  "a spell above level 1"

              let slots =
                  hero.Resources
                  |> Map.exists (fun name pool ->
                      Spellcasting.isSlotPool name && pool.Current = pool.Max && pool.Max > 0)

              if not slots then
                  "no spell slots"
      if own.IsEmpty then
          "no gear"
      if not (canBe scores) then
          $"ability scores that no new hero has: %A{scores}"
      if hero.Pronouns.IsNone then
          "no pronouns"
      if hero.Concept.Trim() = "" || hero.Visual.Trim() = "" then
          "no concept or no look" ]
    |> List.map (fun fault -> $"""{hero.Name} the {Option.defaultValue "nobody" hero.Class}: {fault}""")

/// Act 1 of a plan that is there from page 0 (a campaign file): who and what its events need is made, where it can be reached.
let private planFaults (world: World) : string list =
    let reached = reached world world.PartyLocation

    let rec placeOf (entity: EntityRef) =
        match entity with
        | EntityRef.Location id -> Some id
        | EntityRef.Character id -> world.Characters.TryFind id |> Option.map _.Location
        | EntityRef.Item id ->
            world.Items.TryFind id
            |> Option.bind (fun item ->
                match item.Holder with
                | InLocation place -> Some place
                | HeldBy who -> placeOf (EntityRef.Character who)
                | InContainer other -> placeOf (EntityRef.Item other))
        | _ -> None

    match world.Arc with
    | None -> []
    | Some arc ->
        let first = arc.Beats |> List.filter (fun beat -> beat.Act = 1)

        [ if first.IsEmpty then
              "act 1 has no events"
          for beat in first do
              for key in beat.Needs @ (beat.Routes |> List.choose _.Via) do
                  match StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf |> Option.bind placeOf with
                  | Some place when reached.Contains place -> ()
                  | Some _ -> "act 1 needs somebody or something out of reach"
                  | None -> "act 1 needs somebody or something that is not made" ]

/// What is wrong with the world that a story starts with.
let worldFaults (world: World) : string list =
    [ yield! Invariants.check Evolve.empty world
      if world.Party.IsEmpty then
          "no heroes"
      if world.Clock < GameTime 0 || world.Clock >= GameTime(24 * 60) then
          $"the story starts at {world.Clock}, after its first day"
      yield! mapFaults world
      for id in world.Party do
          yield! heroFaults world world.Characters[id]
      yield! planFaults world ]

/// The letters of the longest request about this story as it begins: the storyteller's state, and the reviser's.
let letters (events: Event list) : int * int =
    let world = Evolve.fold Evolve.empty events
    let page = { Blank.page 0 with Events = events }

    (Slice.stateSlice world [ page ]).Length,
    world.Arc
    |> Option.map (fun arc -> (ArcPrompts.reviseUser world [] arc (ActBreak 1)).Length)
    |> Option.defaultValue 0

/// What is wrong with page 0 before a word of it is written: its world, the same story read back from its file, and the
/// page that the player sees.
let faults (events: Event list) : string list =
    let world = Evolve.fold Evolve.empty events
    let page = { Blank.page 0 with Events = events }

    let header: StoryHeader =
        { LogVersion = Store.currentLogVersion
          Id = "start"
          Title = world.Bible.Title
          Seed = 1UL
          Created = System.DateTimeOffset.UnixEpoch
          Parent = None
          Style = None
          Difficulty = None
          Follows = None }

    [ yield! worldFaults world
      match Json.deserialize<Page>(Json.serialize page) with
      | Error error -> $"it cannot be read back: {error}"
      | Ok read ->
          if Evolve.fold Evolve.empty read.Events <> world then
              "it is another world when it is read back"

      let view = StoryView.ofStory { Header = header; Pages = [ page ] }

      if (view.Party |> List.map _.Name) <> (world.Party |> List.map (fun id -> world.Characters[id].Name)) then
          "the page shows another party" ]

/// Page 0's events before a model is asked, as `Backend.live` begins a story.
let pageOf (campaigns: CampaignStore.Ready list) (known: RegionStore.KnownOpening list) (beginning: Backend.Beginning) =
    match beginning with
    | Backend.Planned events -> Ok events
    | Backend.Written(spec, _) -> NextLand.begun spec
    | Backend.NextBook _ -> Error [ "a next book has tests of its own" ]
    | Backend.FromTale key ->
        match Backend.campaignOf campaigns key with
        | Some ready -> Ok ready.Events
        | None -> Backend.openingOf known key |> Result.mapError List.singleton |> Result.bind NextLand.begun

/// Page 0's events of a new story, through the request that the page sends, or why it is refused. `card`: a tale's
/// or a land's; a land of ours is only ever drawn. `heroes`: the player's own, None for the ones that come with it.
let start
    (campaigns: CampaignStore.Ready list)
    (known: RegionStore.KnownOpening list)
    (backend: Backend.Backend)
    (card: Backend.Tale)
    (heroes: Creation.PcChoice list option)
    : Result<Event list, string list> =
    let isOnShelf = backend.Tales |> List.exists (fun tale -> tale.Key = card.Key)

    let request: Program.NewStoryRequest =
        { Tale = if isOnShelf then Some card.Key else None
          Surprise = if isOnShelf then None else Some true
          Party = heroes
          World = None
          Style = None
          Difficulty = None
          Brief = None
          Said = None
          People = None }

    Program.newStoryOf
        (fun _ -> Error "nobody")
        (fun () -> Some card)
        backend.WithHeroes
        backend.Tales
        (Json.serialize request)
    |> Result.bind (fun (_, beginning, _) -> pageOf campaigns known beginning)

/// Every march that a story from this land can take: acts 2 and 3, each beside the land before it.
let chains (lands: StoryLand list) (home: StoryLand) : (StoryLand * StoryLand) list =
    let beside (land: StoryLand) =
        land.Beside
        |> List.choose (fun (name, _) -> lands |> List.tryFind (fun land -> land.Name = name))
        |> List.filter (fun land -> land.Name <> home.Name)

    [ for second in beside home do
          for third in beside second do
              second, third ]

/// The two later lands of a story, each made as its act begins, its road laid and walked to its first place, and the road
/// home. `plan`: any plan of three acts, for its shape alone.
let marchFaults (known: StoryLand list) (plan: Arc) (start: World) (second: StoryLand, third: StoryLand) : string list =
    let landOf number =
        match number with
        | 2 -> Some second.Name
        | 3 -> Some third.Name
        | _ -> None

    let arc =
        { plan with
            Cast = []
            Beats = []
            Acts = plan.Acts |> List.map (fun act -> { act with Land = landOf act.Number }) }

    let begun = Evolve.fold start [ ArcDrafted arc ]
    let kept = (NextLand.settled known begun arc).Acts |> List.map _.Land

    /// To this place by its own page, whatever stops them there.
    let rec walk (tries: int) (world: World) (goal: LocationId) =
        match Road.alone [] world goal with
        | None when world.PartyLocation = goal -> Ok world
        | None ->
            match Road.journey (Road.known [] world) world goal with
            | Some _ -> Ok(Evolve.fold world [ PartyMoved(goal, world.Party) ])
            | None -> Error $"no road from {world.Locations[world.PartyLocation].Name}"
        | Some _ when tries = 0 -> Error "the road has no end"
        | Some journey ->
            let after = Evolve.fold world (Road.travel (Rng.seeded (uint64 tries)) None [] world journey)

            if after.PartyLocation = goal then
                Ok after
            else
                // What stopped them is dealt with.
                let gone =
                    [ for character in after.Characters.Values do
                          if
                              character.Location = after.PartyLocation && not (List.contains character.Id after.Party)
                          then
                              LifeChanged(character.Id, Dead) ]

                walk (tries - 1) (Evolve.fold after gone) goal

    // `before`: the land that they come from, where they are now.
    let into (land: StoryLand) number (before: string) (world: World) =
        // The road leaves from the last land that the pages went to.
        let pages =
            [ { Blank.page 1 with
                  Events =
                      [ StoryBegan(start.Bible, start.PartyLocation); PartyMoved(world.PartyLocation, world.Party) ] } ]

        let made =
            Evolve.fold
                world
                (NextLand.opened known pages world (arc.Acts |> List.find (fun act -> act.Number = number)))

        match made.Regions |> List.tryFind (fun region -> region.Name = land.Name) with
        | None -> made, [ $"{land.Name} is not made" ]
        | Some region ->
            match region.Places |> Seq.tryHead |> Option.bind (CastMade.longRoad made) with
            | None -> made, [ $"{land.Name} has no road" ]
            | Some road ->
                let open' = Evolve.fold made (CastMade.laid made road)

                match walk 9 open' road.Gate with
                | Error fault -> open', [ $"to {land.Name}: {fault}" ]
                | Ok there ->
                    let gate = there.Locations[road.Gate].Name

                    there,
                    [ yield! mapFaults there
                      yield! Invariants.check open' there
                      let from = World.regionOf road.Near there |> Option.map _.Name
                      let days = land.Beside |> List.tryFind (fst >> (=) before) |> Option.map snd

                      if from <> Some before || Some road.Way.Miles <> (days |> Option.map ((*) 24)) then
                          $"the road into {land.Name} is {road.Way.Miles} miles from {from}"

                      if gate <> land.Spec.StartName then
                          $"the road into {land.Name} ends at {gate}"

                      if there.Weather <> land.Spec.Weather then
                          $"{land.Name} has the weather {there.Weather}" ]

    let there, first = into second 2 start.Regions.Head.Name begun
    let last, next = into third 3 second.Name there

    let home =
        match walk 18 last start.PartyLocation with
        | Error fault -> [ $"home: {fault}" ]
        | Ok world when world.Weather <> start.Weather -> [ $"home has the weather {world.Weather}" ]
        | Ok _ -> []

    [ if kept <> [ None; Some second.Name; Some third.Name ] then
          $"the lands of its acts are {kept}"
      yield! first
      yield! next
      yield! home ]
