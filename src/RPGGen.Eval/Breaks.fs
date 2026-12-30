/// What a bug hunt looks for in a story's log, by code alone (#593, docs/design/seam-hunt.md): states that the rules do not
/// allow, and changes that nothing on the page stands behind. `Rule`, `Dead`, `Twice` and `Stuck` are faults as they stand.
/// `Lost`, `Again`, `Free` and `Refused` are to be read: an honest page can have them.
module RPGGen.Eval.Breaks

open RPGGen.Core

type Kind =
    /// An invariant of Core is broken, or a level does not fit its XP.
    | Rule
    /// Somebody dead rolls, is paid, promises or fights.
    | Dead
    /// A quest ended, a promise paid or a foe's XP given for the second time.
    | Twice
    /// The party cannot go on.
    | Stuck
    /// Coin or a thing left the party, and nothing came for it.
    | Lost
    /// A thing was made that the party has, or that lies here, already.
    | Again
    /// The party gained something, and nothing in the state stands behind it (`Gains`).
    | Free
    /// The game refused an act or an op.
    | Refused

type Break = { Page: int; Kind: Kind; What: string }

let private name (world: World) (id: CharacterId) = World.characterName world id

let private isDead (world: World) (id: CharacterId) = world.Characters.TryFind id |> Option.exists _.Life.IsDead

let private isWhole (item: Item) = not (item.Tags.Contains "destroyed")

let private rules (before: World) (after: World) =
    [ yield! Invariants.check before after
      for hero in World.heroes after do
          let level = Srd.levelForXp hero.Xp

          if level <> hero.Level then
              $"{hero.Name} is level {hero.Level} with {hero.Xp} XP" ]

/// The dead of the world before the page who roll on it.
let private deadRolls (before: World) (page: Page) =
    page.Rolls
    |> List.choose (function
        | Checked(who, _, _, _, _)
        | Contested(who, _, _, _, _)
        | Attacked(who, _, _, _, _, _, _, _)
        | Helped(who, _, _)
        | DeathSave(who, _, _)
        | Closed(who, _, _) when isDead before who -> Some $"{name before who} is dead and rolls"
        | Attacked(_, target, _, _, _, _, _, _) when isDead before target ->
            Some $"{name before target} is dead and is struck"
        | _ -> None)

/// What an event does that `world`, as it is before the event, does not allow.
let private wrongs (world: World) (event: Event) : (Kind * string) list =
    let dead who what = if isDead world who then [ Dead, $"{name world who} is dead and {what}" ] else []

    // A promise may be paid in parts; what is left of it is its amount.
    let promised id gold what =
        match world.Promises |> List.tryFind (fun promise -> promise.Id = id) with
        | Some promise ->
            [ if not promise.Open || gold > promise.Amount then
                  Twice, $"the promise '{promise.For}' is {what} again"
              yield! dead promise.From $"what they owe is {what}" ]
        | None -> []

    match event with
    | GoldChanged(who, gold) when gold > 0 -> dead who "is given gold"
    | XpGained(who, _) -> dead who "gains XP"
    | Healed(who, _, _) -> dead who "is healed"
    | AttitudeChanged(who, attitude) -> dead who $"becomes {attitude}"
    | PromiseMade promise -> dead promise.From "promises something"
    | PromisePaid(id, gold) -> promised id gold "paid"
    | PromiseKept id -> promised id 0 "kept"
    | CompanionJoined who -> dead who.Id "joins the party"
    | CombatantJoined fighter -> dead fighter.Id "joins the fight"
    | FightBegan combat -> combat.Order |> List.collect (fun fighter -> dead fighter.Id "is in the fight that begins")
    | RansomAsked(who, _) -> dead who "asks for gold"
    | QuestEnded(id, _) ->
        match world.Quests.TryFind id with
        | Some quest when not quest.Status.IsActive -> [ Twice, $"the quest '{quest.Title}' ends again" ]
        | _ -> []
    | _ -> []

/// Whether the party has the thing on it, in a pack or in a hand.
let private ours (world: World) (item: Item) =
    isWhole item
    && World.keeperOf world item |> Option.exists (fun keeper -> List.contains keeper world.Party)

/// Things made on the page under the name of one that the party has, or that lies here, already. What somebody new, or
/// somebody who joins the party on the page, comes with is theirs.
let private again (before: World) (page: Page) =
    let isNewcomer (holder: Holder) =
        match holder with
        | HeldBy who ->
            not (before.Characters.ContainsKey who)
            || page.Events
               |> List.exists (function
                   | CompanionJoined joined -> joined.Id = who
                   | _ -> false)
        | _ -> false

    page.Events
    |> List.choose (function
        | ItemCreated made when not (isNewcomer made.Holder) ->
            before.Items.Values
            |> Seq.tryFind (fun item ->
                isWhole item
                && Slug.ofName item.Name = Slug.ofName made.Name
                && (ours before item || item.Holder = InLocation before.PartyLocation))
            |> Option.map (fun item -> $"{made.Name} is made again; {Id.item item.Id} is there")
        | _ -> None)

/// Coin and things that left the party for nothing: no coin and no thing came, and nobody left with what is theirs. A thing
/// put down where they stand is theirs to take up again.
let private lost (before: World) (after: World) (page: Page) =
    let purse (world: World) = before.Party |> List.choose world.Characters.TryFind |> List.sumBy _.Purse

    let held (world: World) =
        world.Items.Values
        |> Seq.filter (ours world)
        |> Seq.map (fun item -> item.Id, item.Quantity)
        |> Map.ofSeq

    let had, has = held before, held after
    let spent = purse before - purse after

    let gone =
        [ for id in had.Keys do
              if not (has.ContainsKey id) then
                  let item = after.Items[id]

                  match World.keeperOf after item, item.Holder with
                  | _ when not (isWhole item) -> $"{item.Name} is destroyed"
                  | Some keeper, _ -> $"{item.Name} is now with {name after keeper}"
                  | None, InLocation place when place = after.PartyLocation -> ()
                  | None, _ -> $"{item.Name} is left behind" ]

    let came =
        has |> Map.exists (fun id count -> had.TryFind id |> Option.forall (fun before -> count > before))

    // A bed, a meal, a cure and a robber's demand are what coin is for, and leave nothing in the pack.
    let used =
        Evolve.pageEvents page
        |> List.exists (function
            | Healed _
            | RansomPaid _
            | LongRestEnded _
            | RideOffered _
            | CompanionLeft _ -> true
            | _ -> false)

    if came || used then
        []
    else
        [ if spent > 0 then
              $"{spent} gold is gone and nothing came for it"
          if spent >= 0 then
              for thing in gone do
                  $"{thing}, and nothing came for it" ]

/// Why the party cannot go on from here, while the book is open.
let private stuck (pages: Page list) (moved: bool) (world: World) =
    if World.partyDead world || StoryArc.closed world then
        []
    else
        let foes =
            world.Combat
            |> Option.map (fun combat ->
                combat.Order
                |> List.filter (fun fighter -> fighter.Side = FoeSide && not (isDead world fighter.Id))
                |> List.length)

        let ways =
            world.Locations.TryFind world.PartyLocation
            |> Option.map (fun place ->
                place.Exits |> List.filter (fun exit -> (World.shutBetween world place.Id exit.To).IsNone))

        [ if foes = Some 0 then
              "a fight goes on with no foe left"
          if ways = Some [] && world.Locations.Count > 1 then
              $"no open way leads out of {World.placeName world world.PartyLocation}"
          // The map is costly to draw, so only where the page moved them.
          if moved && world.Combat.IsNone && not (World.allDown world) then
              let places = (Chart.ofPages pages world).Places

              if
                  places |> List.exists (fun place -> not place.Here && place.State.IsVisited)
                  && not (places |> List.exists _.MaySetOut)
              then
                  "the map offers no place to set out for, though they have been elsewhere" ]

let private refused (page: Page) =
    [ for roll in page.Rolls do
          match roll with
          | RollResult.Refused(_, reason) -> $"act: {reason}"
          | _ -> ()
      for rejection in page.Rejected do
          for error in List.truncate 1 rejection.Errors do
              $"op: {error}" ]

/// Every break of a story after its page 0, or after page `from`, in order. A state that stays is told once, on the page
/// where it begins.
let after (from: int) (pages: Page list) : Break list =
    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    let onPage index (page: Page) =
        let before, now = worlds[index], worlds[index + 1]
        let kinds kind = List.map (fun what -> kind, what)

        let events =
            Evolve.pageEvents page
            |> List.mapFold (fun world event -> wrongs world event, Evolve.evolve world event) before
            |> fst
            |> List.concat

        let state =
            stuck (List.take (index + 1) pages) (now.PartyLocation <> before.PartyLocation) now |> kinds Stuck

        kinds Rule (Invariants.checkPage before page)
        @ kinds Dead (deadRolls before page)
        @ events
        @ kinds Lost (lost before now page)
        @ kinds Again (again before page)
        @ kinds Refused (refused page),
        kinds Rule (rules before now) @ state

    // How it stood on the page before: a start may be wrong already, as a story whose heroes were raised by hand is.
    let _, standing = onPage from pages[from]

    let found =
        pages
        |> List.indexed
        |> List.skip (from + 1)
        |> List.map (fun (index, page) -> page.Number, onPage index page)

    // The foes whose XP came, page by page: Core notes them when a fight ends.
    let paid =
        pages
        |> List.collect (fun page ->
            Evolve.pageEvents page
            |> List.collect (function
                | FoesPaid foes -> foes |> List.map (fun foe -> page.Number, foe)
                | _ -> []))
        |> List.groupBy snd
        |> List.collect (fun (foe, times) ->
            times
            |> List.tail
            |> List.map (fun (page, _) ->
                { Page = page
                  Kind = Twice
                  What = $"the XP for {Id.character foe} comes again" }))
        |> List.filter (fun one -> one.Page > from)

    let _, breaks =
        found
        |> List.fold
            (fun (standing, breaks) (page, (broken, state)) ->
                let news = state |> List.filter (fun one -> not (List.contains one standing))

                state,
                breaks
                @ (broken @ news
                   |> List.distinct
                   |> List.map (fun (kind, what) ->
                       { Page = page
                         Kind = kind
                         What = what })))
            (standing, [])

    // Health that needs nothing behind it, which the hunter's score does not know: Hit Dice, an hour or more of rest or road, and
    // the 1 hit point somebody wakes with.
    let isRest (page: Page) (gain: Gains.Gain) =
        let minutes =
            page.Events
            |> List.sumBy (function
                | TimeAdvanced minutes -> minutes
                | _ -> 0)

        gain.Kind.IsHitPoints
        && (gain.Amount = 1 || minutes >= 60 || page.Events |> List.exists _.IsHitDiceSet)

    let free =
        [ for page, gains in Gains.ofStory pages do
              if page.Number > pages[from].Number then
                  for gain in gains |> List.filter (fun gain -> Gains.isFind gain && not (isRest page gain)) do
                      { Page = page.Number
                        Kind = Free
                        What = Gains.words gain } ]

    breaks @ paid @ free |> List.sortBy _.Page

let ofStory = after 0
