/// Dangers that arrive, after a warning (#286, docs/design/dangers.md). A page shows the foe threatening the party,
/// the next page is the player's to answer, and only then does code start the fight, as the page after that closes.
/// One danger at a time, kept in the notebook. The model only reads the page (was that a threat? was it answered?);
/// code decides who may threaten, when they strike and when they let it go. Pure: the plot step asks and records.
module RPGGen.Core.Dangers

/// Pages after a danger ends, or after a fight's last round, on which no new one begins.
let restPages = 3

/// Pages a strike may hold back before the danger is let go.
let maxWaits = 2

/// The most XP the Hostile foes at the party's place may total: half the party's Low budget (coordinator, 22 Dec).
let limit (world: World) = Encounter.budget Low world / 2

/// The story's own people (the arc's and the side quests' cast): no danger while their part is written.
let isCast (world: World) (id: CharacterId) =
    (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)
    |> List.exists (fun entry -> StoryArc.entityOf entry = Some(Character id))

/// The story still has a part for them. Not the plan's danger once it has turned on the heroes (`Menaces.rising`).
let private isNeeded (world: World) (id: CharacterId) = isCast world id && not (Menaces.hasRisen world id)

/// The Hostile foes at the party's place, with `joining` counted there too, are few and weak enough, and the story needs none
/// of them. The plan's own danger may be stronger than a stray foe.
let private fair (world: World) (joining: Character list) =
    let foes = Encounter.foesAt world world.PartyLocation @ joining |> List.distinctBy _.Id

    let isLight =
        if foes |> List.exists (fun foe -> Menaces.hasRisen world foe.Id) then
            Menaces.weighed foes <= Menaces.limit world
        else
            foes |> List.sumBy (_.StatBlock >> Menaces.weight) <= limit world

    isLight && foes |> List.forall (fun foe -> not (isNeeded world foe.Id))

let heroDown (world: World) =
    world.Party |> List.choose world.Characters.TryFind |> List.exists (fun hero -> hero.Life = Down)

/// Half or more of the heroes who live have less than half their hit points (coordinator, 31 Dec), or they are casters alone
/// with no slot left, who lose twice as often (docs/design/real-dangers.md section 18): no danger begins its attack on them.
/// It waits, and the players may take as long as they like.
let isWorn (world: World) =
    let heroes = World.heroes world |> List.filter (fun hero -> hero.Life <> Dead)

    let hurt = heroes |> List.filter (fun hero -> hero.Life = Down || 2 * hero.Hp.Current < hero.Hp.Max)

    let hasSlot (hero: Character) =
        hero.Resources |> Map.exists (fun pool left -> Sheet.isSlotPool pool && left.Current > 0)

    not heroes.IsEmpty
    && (2 * hurt.Length >= heroes.Length || Menaces.onlyCasters world && not (List.exists hasSlot heroes))

let private isFoe (character: Character) =
    character.Kind = NonPlayer && character.Attitude = Hostile && character.Life = Alive

/// The tags that say somebody is tied, or a prisoner.
let heldTags (character: Character) =
    let words = set [ "captured"; "captive"; "prisoner"; "bound"; "tied"; "restrained" ]
    character.Tags |> Set.filter (_.Split('-', ' ') >> Array.exists words.Contains)

/// Tied, or somebody's prisoner. A rope outlives the condition, which has a clock; the tag stays.
let isHeld (character: Character) = character.Conditions.ContainsKey Restrained || not (heldTags character).IsEmpty

/// A foe a danger may be about, and that may join its fight: able to attack, and not hidden, since the players could
/// not answer that one.
let mayThreaten (character: Character) =
    isFoe character
    && Sheet.canAct character
    && not (character.Conditions.ContainsKey Restrained || character.Conditions.ContainsKey Charmed)
    && not (
        World.isTaggedHelpless character
        || character.Tags |> Seq.exists (_.Split('-', ' ') >> Array.contains "hidden")
    )

/// A fight was played on one of the last `restPages` pages. No danger begins that soon after one, so a danger in play
/// that sees one ends with it.
let private foughtLately (pages: Page list) = pages |> List.rev |> List.truncate restPages |> List.exists _.Round.IsSome

/// The danger's foe still stands before the party, able and Hostile, with no fight on, and the book is not about to close.
let private menaces (world: World) (danger: Danger) =
    world.Combat.IsNone
    && not (StoryArc.closing world)
    && world.Characters.TryFind danger.Foe
       |> Option.exists (fun foe -> mayThreaten foe && foe.Location = world.PartyLocation)

/// It can still attack: not at an open job, and a fair fight.
let private stands (world: World) (danger: Danger) =
    menaces world danger && not (World.isAtOpenJob world) && fair world []

/// In a safe place only a foe who was there before the last of `pages` is a danger (#575): nobody comes there to attack.
let private belongs (pages: Page list) (world: World) (foe: CharacterId) =
    not (StoryArc.isSafe world)
    || (let before = pages |> List.truncate (pages.Length - 1) |> Evolve.ofPages

        before.Characters.TryFind foe |> Option.exists (fun foe -> foe.Location = world.PartyLocation))

/// The danger in play: its foe may still attack. One that gives way will not (#570).
let current (notebook: DmNotebook) =
    notebook.Danger |> Option.filter (fun danger -> danger.Stage.IsWarned || danger.Stage.IsStriking)

/// The danger in play that can still go on in `world`, with the last of `pages` stored: a fight lately ends it, and so
/// does its foe being gone. The plot step does not run its rule on round pages, so its stage alone does not tell.
let live (pages: Page list) (world: World) =
    current world.Notebook
    |> Option.filter (fun danger -> not (foughtLately pages) && stands world danger && belongs pages world danger.Foe)

/// A danger that has the party's attention: it can still go on, or its foe gives way on the page after the last of `pages`
/// (#570). No event is put on top of it.
let holds (pages: Page list) (world: World) =
    let isGivingWay =
        match world.Notebook.Danger, List.tryLast pages with
        | Some({ Stage = DangerStage.GivingWay on } as danger), Some last -> last.Number = on && menaces world danger
        | _ -> false

    isGivingWay || (live pages world).IsSome

/// A foe already there may become a danger after the last of `pages` (`world`: the state after it): none in play or just
/// over, no fight now or lately, no hero down, not at an open job, and the book not about to close.
let private mayRise (pages: Page list) (world: World) =
    let rested =
        match world.Notebook.Danger, List.tryLast pages with
        | Some { Stage = DangerStage.Over on }, Some last -> last.Number - on > restPages
        | Some _, _ -> false
        | None, _ -> true

    rested
    && world.Combat.IsNone
    && not (World.isAtOpenJob world)
    && not (StoryArc.closing world)
    && not (heroDown world)
    && not (foughtLately pages)

/// A danger may be brought to the party: as `mayRise`, and never to a safe place (#575).
let mayBegin (pages: Page list) (world: World) = not (StoryArc.isSafe world) && mayRise pages world

/// The foe already there that may be a danger: a Hostile one with the party, or one in the next place that the last of
/// `pages` names (the page has it here, the world does not), but not in a safe place. The strongest first.
let private standing (pages: Page list) (page: Page) (world: World) =
    let nextDoor =
        world.Locations.TryFind world.PartyLocation
        |> Option.map (fun place -> place.Exits |> List.map _.To |> Set.ofList)
        |> Option.defaultValue Set.empty

    let foes = world.Characters.Values |> Seq.filter mayThreaten |> Seq.toList
    let here, elsewhere = foes |> List.partition (fun foe -> foe.Location = world.PartyLocation)

    let named =
        elsewhere
        |> List.filter (fun foe -> nextDoor.Contains foe.Location && PlayersView.named foe.Name page.Narration)

    (here |> List.sortByDescending Encounter.xp) @ (named |> List.sortByDescending Encounter.xp)
    |> List.tryFind (fun foe -> fair world [ foe ] && belongs pages world foe.Id)

/// The plan's danger that has turned on the heroes and is with them, while no page has shown it threaten them yet
/// (docs/design/real-dangers.md): the next page is to show it. Without that the storyteller does not know that it has turned.
let turned (pages: Page list) (world: World) : Character option =
    if mayRise pages world then
        Encounter.foesAt world world.PartyLocation
        |> List.filter (fun foe -> mayThreaten foe && Menaces.hasRisen world foe.Id)
        |> List.tryFind (fun foe -> fair world [ foe ] && belongs pages world foe.Id)
    else
        None

/// What the plot step must ask about the last page.
type Question =
    /// Did the page show this foe, an enemy, threatening or closing in on the party?
    | Threatens of Character
    /// Did the party deal with this foe, or get away from it?
    | Answered of Character

/// The question about the last of `pages`, if there is one to ask. None after the opening or a round page.
let question (pages: Page list) : Question option =
    match List.tryLast pages with
    | Some page when page.Number > 0 && page.Round.IsNone ->
        let world = Evolve.ofPages pages

        match current world.Notebook with
        | Some _ ->
            live pages world
            |> Option.bind (fun danger -> world.Characters.TryFind danger.Foe)
            |> Option.map Answered
        | None -> if mayRise pages world then standing pages page world |> Option.map Threatens else None
    | _ -> None

/// A threat, or an answer, read from the odds: the word at `threshold` in both orders.
let private threshold = 0.8

let threatened (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds

/// The party surely did nothing that dealt with the foe. Anything less sure counts for the player: no strike.
let unanswered (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "NO" odds

/// The foe brought to the party's place, if it is not there.
let private bring (world: World) (foe: CharacterId) =
    match world.Characters.TryFind foe with
    | Some character when character.Location <> world.PartyLocation ->
        character :: World.followers world character
        |> List.map (fun one -> CharacterMoved(one.Id, world.PartyLocation))
    | _ -> []

/// A check that does something: not a look, and not what a hero knows or bears. Those answer no foe, whoever they are set
/// against (#570: half of the won rolls that ended a danger only looked at it).
let private isAct (check: CheckKind) =
    match check with
    | SkillCheck(Perception | Insight | Investigation | Arcana | History | Nature | Religion | Medicine | Survival)
    | AbilityCheck(Intelligence | Wisdom | Constitution)
    | SavingThrow(Intelligence | Wisdom | Constitution | Charisma) -> false
    | _ -> true

/// Words, which a mindless foe does not heed.
let private isTalk = Menaces.isTalk

/// The check that this member's contest was rolled with.
let private contested (actions: PlannedAction list) (actor: CharacterId) =
    actions
    |> List.tryPick (fun action ->
        match action.Kind with
        | Contest(mine, _, _) when action.Actor = actor -> Some mine
        | _ -> None)

// ---------- Doing what the foe asked (#492, docs/design/dangers.md section 18) ----------

/// The answer question's words: the player's line does what was asked or answers it plainly (A), does or tells only a part
/// (B), pretends or lies (C), or is something else (D).
let obeyWords = [ "A"; "B"; "C"; "D" ]

/// A clear A in every order makes the line an answer. The bar was set on tuning lines, where the surest lie had 0.68.
let obeys (odds: Map<string, float> option list) = Odds.allAtLeast 0.7 obeyWords "A" odds

/// The reason on an act that does what the foe asked, or answers it plainly.
[<Literal>]
let ObeyedReason = "does what was asked, or answers it plainly"

/// The party did what the foe asked on a page with these acts.
let obeyed (actions: PlannedAction list) = actions |> List.exists (fun action -> action.Kind = NoRoll ObeyedReason)

/// The members who can act, with an act of their own that is possible: only they can answer.
let private able (world: World) (actions: PlannedAction list) =
    actions
    |> List.filter (_.Kind.IsImpossible >> not)
    |> List.map _.Actor
    |> List.filter (fun actor ->
        List.contains actor world.Party && world.Characters.TryFind actor |> Option.exists Sheet.canAct)

/// Whether this member's act may be the answer to the foe: words to it or to nobody named, or an act without a roll. Any
/// other roll is the hero's own, and stays.
let mayObey (world: World) (foe: CharacterId) (action: PlannedAction) =
    not (able world [ action ]).IsEmpty
    && (match action.Kind with
        | Check(_, check, _, _, against) ->
            isTalk check && against |> Option.forall ((=) (ObstacleId(Id.character foe)))
        | Contest(check, opponent, _) -> isTalk check && opponent = foe
        | NoRoll _ -> true
        | _ -> false)

/// An act behind the foe's back or against it: its dice decide, not the words.
let private isWorkedOn (foe: CharacterId) (action: PlannedAction) =
    match action.Kind with
    | Contest(_, opponent, _) when opponent = foe -> true
    | Check(_, SkillCheck(Stealth | SleightOfHand | Deception), _, _, _)
    | Contest(SkillCheck(Stealth | SleightOfHand | Deception), _, _) -> true
    | _ -> false

/// Whether to ask at all: somebody can answer, and nobody strikes on the page. With no act that may be the answer, also not
/// when somebody sneaks, tricks or works against the foe: a line of only that is none.
let mayBeObeyed (world: World) (foe: CharacterId) (actions: PlannedAction list) =
    not (able world actions).IsEmpty
    && (List.exists (mayObey world foe) actions || not (List.exists (isWorkedOn foe) actions))
    && not (
        actions
        |> List.exists (fun action -> action.Kind.IsAttack || (ActionKinds.harmfulCast action.Kind).IsSome)
    )

/// The page's acts once the party has done what the foe asked: the words to it need no roll, and their intent says so (the
/// Interpreter's often says "tries to persuade"). With no such words, the first act without a roll was the answer; its intent
/// stays, since the rulings know it by that. With neither, the answer is an act of its own: the Interpreter at times writes only
/// what else they do (three of nine plain answers in play, two of them struck).
let settleObeyed (world: World) (foe: CharacterId) (actions: PlannedAction list) =
    let isAnswer = mayObey world foe
    let isWords action = isAnswer action && not action.Kind.IsNoRoll

    if List.exists isWords actions then
        actions
        |> List.map (fun action ->
            if isWords action then
                { action with
                    Intent = $"{action.Intent.TrimEnd().TrimEnd('.')} ({ObeyedReason})"
                    Kind = NoRoll ObeyedReason }
            else
                action)
    else
        match List.tryFindIndex isAnswer actions with
        | Some first ->
            actions
            |> List.updateAt
                first
                { actions[first] with
                    Kind = NoRoll ObeyedReason }
        | None ->
            actions
            @ [ for actor in able world actions |> List.truncate 1 do
                    { Actor = actor
                      Intent = "does as told, or answers"
                      Kind = NoRoll ObeyedReason } ]

/// How a won roll answered the foe.
type private Answer =
    /// Every member who did anything hid, and won.
    | Hid
    /// An act against the foe, or a way out taken or barred.
    | Met

/// The members' blows at this foe: whether each hit.
let private blows (world: World) (foe: CharacterId) (rolls: RollResult list) =
    rolls
    |> List.choose (function
        | Attacked(attacker, target, _, _, _, isHit, _, _) when List.contains attacker world.Party && target = foe ->
            Some isHit
        | _ -> None)

/// A member's won roll that by its own kind or target answers the foe: an act against it (a check or a contest), an act against a way out of here (fleeing, or barring the door), or hiding, when the whole party does. Any
/// other won roll, such as a search, is no answer. Doing what it asked is one without a roll (#492).
let private wonAnswer (world: World) (foe: CharacterId) (actions: PlannedAction list) (rolls: RollResult list) =
    let isExit id =
        Obstacles.here world |> List.exists (fun candidate -> candidate.Id = id && candidate.Obstacle.IsWay)

    let isMindless =
        world.Characters.TryFind foe
        |> Option.exists (fun foe -> Srd.temperament foe.StatBlock = Srd.Mindless)

    let isMet check = isAct check && check <> SkillCheck Stealth && not (isMindless && isTalk check)

    let answers actor check =
        isMet check
        && actions
           |> List.exists (fun action ->
               match action.Kind with
               | Check(_, asked, _, _, Some against) when action.Actor = actor && asked = check ->
                   against = ObstacleId(Id.character foe) || isExit against
               | _ -> false)

    // Hiding from somebody who is not here is rolled as a check (#456).
    let isHiding (action: PlannedAction) =
        match action.Kind with
        | Check(_, SkillCheck Stealth, _, _, _)
        | Contest(SkillCheck Stealth, _, _) -> true
        | _ -> false

    let isLost =
        function
        | Checked(actor, SkillCheck Stealth, _, _, false) -> List.contains actor world.Party
        | Contested(actor, _, _, _, false) -> List.contains actor world.Party
        | _ -> false

    let isMetBy =
        function
        | Checked(actor, check, _, _, true) -> List.contains actor world.Party && answers actor check
        | Contested(actor, _, opponent, _, true) ->
            List.contains actor world.Party && opponent = foe && contested actions actor |> Option.forall isMet
        | _ -> false

    if obeyed actions || List.exists isMetBy rolls then
        Some Met
    elif not actions.IsEmpty && List.forall isHiding actions && not (List.exists isLost rolls) then
        Some Hid
    else
        None

/// The danger after the last of `pages` (it ends in silence only when the page has the foe gone, helpless, won over or
/// fought: else the foe gives way on the next page, which tells it, #570), given `question` and whether its answer was a sure one (`threatened` for
/// Threatens, `unanswered` for Answered), and the events that bring its foe here. `world` is the state after the
/// page. Nothing moves after the opening or a round page.
let after (pages: Page list) (asked: Question option) (sure: bool) : Danger option * Event list =
    let world = Evolve.ofPages pages
    let before = world.Notebook.Danger

    match List.tryLast pages with
    | Some page when page.Number > 0 && page.Round.IsNone ->
        let over (danger: Danger) =
            Some
                { danger with
                    Stage = DangerStage.Over page.Number }

        let at stage (danger: Danger) = Some { danger with Stage = stage }

        // A won roll answered it on the page itself, which told that the foe gave way (`givesWay`).
        let isAnswered (danger: Danger) = (wonAnswer world danger.Foe page.Actions page.Rolls).IsSome

        match current world.Notebook, asked with
        | None, _ when before |> Option.exists _.Stage.IsGivingWay -> before |> Option.bind over, []
        | None, Some(Threatens foe) when sure ->
            Some
                { Foe = foe.Id
                  Stage = DangerStage.Warned page.Number },
            bring world foe.Id
        | None, _ -> before, []
        | Some danger, _ ->
            // After a long rest that ended on the page it does not strike: the foe left them a whole night.
            match (live pages world).IsSome && not (page.Events |> List.exists _.IsLongRestEnded), danger.Stage with
            | _ when isAnswered danger -> over danger, []
            // Not answered, and it would strike: it waits while they are badly hurt, and warns them again.
            | true, _ when sure && isWorn world -> at (DangerStage.Warned page.Number) danger, []
            | true, DangerStage.Warned on when sure && not (List.contains true (blows world danger.Foe page.Rolls)) ->
                at (DangerStage.Striking(on, 0)) danger, []
            | true, DangerStage.Striking(on, waits) when sure && waits + 1 < maxWaits ->
                at (DangerStage.Striking(on, waits + 1)) danger, []
            | _ when menaces world danger && not (foughtLately pages) ->
                at (DangerStage.GivingWay page.Number) danger, []
            | _ -> over danger, []
    | _ -> before, []

let private won (world: World) (actions: PlannedAction list) (rolls: RollResult list) =
    rolls
    |> List.exists (fun roll ->
        match roll with
        | Checked(actor, check, _, _, success) -> success && List.contains actor world.Party && isAct check
        | Contested(actor, _, _, _, success) ->
            success && List.contains actor world.Party && contested actions actor |> Option.forall isAct
        | Attacked(attacker, _, _, _, _, hit, _, _) -> hit && List.contains attacker world.Party
        | _ -> false)

/// Whether the page being written ends with the danger's attack: its player did not answer the warning, and on this
/// page no hero is down, the party is not `isWorn`, none has won an act (that too may be an answer; the page after the question decides), nobody did
/// what the foe asked and no long rest ended. The last of `pages` must be the one whose answer was judged: if a plot step was lost, nothing
/// strikes. `world`: the state after the page's dice, before the Resolver, so the Resolver can be told.
let strikes (pages: Page list) (world: World) (actions: PlannedAction list) (rolls: RollResult list) =
    match live pages world |> Option.map _.Stage, List.tryLast pages with
    | Some(DangerStage.Striking(on, waits)), Some last ->
        last.Number = on + 1 + waits
        && not (heroDown world || isWorn world)
        && not (won world actions rolls)
        && not (obeyed actions)
        && (let before = Evolve.ofPages pages
            world.LastLongRest = before.LastLongRest && World.nightLeft world = World.nightLeft before)
    | _ -> false

/// What the page did to the foe, or gave it, that may be the party's answer though no dice were rolled: a condition or
/// a tag on it, an item it now holds, coin it got or a member paid (not to another member, #324). A tag on the place is not one: saved strike pages
/// had only scenery there ("slippery"; spikes/dangers-286/held.fsx).
let private mayAnswer (world: World) (foe: CharacterId) (events: Event list) (event: Event) =
    let inParty who = List.contains who world.Party

    let gotByMember paid =
        events
        |> List.exists (function
            | GoldChanged(who, gold) -> inParty who && gold >= paid
            | _ -> false)

    match event with
    // Their own deed at an act's great moment has settled it (docs/design/deed-turns.md).
    | MomentFaced(_, _, Faced.Deed(_, _, Some who, true)) -> who = foe
    | ConditionAdded(who, _, _)
    | TagSet(Character who, _)
    | ItemTransferred(_, HeldBy who) -> who = foe
    | GoldChanged(who, gold) -> (who = foe && gold > 0) || (gold < 0 && inParty who && not (gotByMember -gold))
    | _ -> false

/// The fight a striking danger starts as its page closes (`Combat.ambush`), never by surprise: every foe there that can
/// attack. `events`: the page's, dice and ops. None when they took the foe away (it left, fell or was won over; the
/// party left) or may have answered it: the strike then waits, and the page is judged like any other. In a safe place
/// nobody who came on this page strikes (#575).
let attack (world: World) (events: Event list) : Op list =
    match current world.Notebook with
    | Some danger when
        stands world danger
        && not (heroDown world || isWorn world)
        && not (events |> List.exists (mayAnswer world danger.Foe events))
        ->
        let hasCome (foe: CharacterId) =
            events
            |> List.exists (function
                | CharacterMoved(who, _) -> who = foe
                | CharacterCreated made -> made.Id = foe
                | _ -> false)

        let foes =
            Encounter.foesAt world world.PartyLocation
            |> List.filter (fun foe -> mayThreaten foe && not (StoryArc.isSafe world && hasCome foe.Id))
            |> List.map _.Id

        if List.contains danger.Foe foes then
            [ StartFight(foes, false, "a danger the party was warned of strikes") ]
        else
            []
    | _ -> []

/// What a foe does who gives way (#570).
[<RequireQualifiedAccess>]
type Yields =
    /// Gives up the threat, and stays: a person with whom the party is talking.
    | StandsDown
    /// Goes off, to this place.
    | Goes of toward: LocationId
    /// Goes off to this place, since the party hid from it.
    | LosesThem of toward: LocationId
    /// Has nowhere to go, or cannot be spoken to, and comes no closer.
    | HangsBack
    /// One of the story's own people: does not strike here, and stays what they are.
    | HoldsBack

/// Why the foes give way on the page being written.
[<RequireQualifiedAccess>]
type Reason =
    /// The dice of this page: the party's act worked.
    | Won
    /// The party hid.
    | Hidden
    /// The page before, by which the party had held them off or might have.
    | Before
    /// No fair fight: they want something else here than a fight.
    | Elsewhere

/// Whether the foe of a danger gives way as the page being written closes, and why. The last of `pages` must be the one
/// that was judged, as for `strikes`. `world`: the state after the page's dice.
let givesWay (pages: Page list) (world: World) (actions: PlannedAction list) (rolls: RollResult list) : Reason option =
    match world.Notebook.Danger, List.tryLast pages with
    // Whoever strikes at the foe wants the fight, and may have it.
    | Some danger, Some last when
        menaces world danger && not (foughtLately pages) && (blows world danger.Foe rolls).IsEmpty
        ->
        let answered =
            wonAnswer world danger.Foe actions rolls
            |> Option.map (function
                | Hid -> Reason.Hidden
                | Met -> Reason.Won)

        match danger.Stage with
        | DangerStage.GivingWay on when last.Number = on ->
            Some(if fair world [] then Reason.Before else Reason.Elsewhere)
        | DangerStage.Warned on when last.Number = on -> answered
        | DangerStage.Striking(on, waits) when last.Number = on + 1 + waits -> answered
        | _ -> None
    | _ -> None

/// The way that a foe goes off by: unlocked (hidden ones too, a foe knows its ground), and not to a safe place if another
/// leads elsewhere.
let private wayOff (world: World) =
    world.Locations.TryFind world.PartyLocation
    |> Option.bind (fun here ->
        here.Exits
        |> List.filter (fun way ->
            way.To <> here.Id && world.Locations.ContainsKey way.To && not (way.Tags.Contains "locked"))
        |> List.sortBy (fun way -> world.Judged.TryFind way.To = Some true)
        |> List.tryHead)
    |> Option.map _.To

/// Whether the party tries words on this page, or did on the last: then a person who gives way stays, to be spoken to.
let private isTalking (pages: Page list) (actions: PlannedAction list) =
    let before = pages |> List.tryLast |> Option.map _.Actions |> Option.defaultValue []

    before @ actions
    |> List.exists (fun action ->
        match action.Kind with
        | Check(_, check, _, _, _)
        | Contest(check, _, _) -> isTalk check
        | NoRoll reason -> reason = ObeyedReason
        | _ -> false)

/// What each foe does who gives way for `reason`: all who would have struck, or in no fair fight the danger's own alone.
/// A person goes off, as the pages of the tuning run told it, unless the party is talking with them. `world`: the state
/// as the page closes. Empty when the page has already dealt with the danger's foe, or a fight is on.
let yielding
    (pages: Page list)
    (world: World)
    (actions: PlannedAction list)
    (reason: Reason)
    : (CharacterId * Yields) list =
    match world.Notebook.Danger with
    | Some danger when menaces world danger ->
        let foes =
            Encounter.foesAt world world.PartyLocation
            |> List.filter (fun foe -> mayThreaten foe && (foe.Id = danger.Foe || not reason.IsElsewhere))

        [ for foe in foes ->
              foe.Id,
              match wayOff world with
              | _ when isNeeded world foe.Id -> Yields.HoldsBack
              | Some toward when reason.IsHidden -> Yields.LosesThem toward
              | None when Srd.talks foe.StatBlock -> Yields.StandsDown
              | _ when Srd.talks foe.StatBlock && isTalking pages actions -> Yields.StandsDown
              | Some toward -> Yields.Goes toward
              | None -> Yields.HangsBack ]
    | _ -> []

/// The events of foes who give way. One who goes off stays gone: "fled" keeps a danger from ever being about them.
let yielded (foes: (CharacterId * Yields) list) : Event list =
    foes
    |> List.collect (fun (foe, how) ->
        match how with
        | Yields.StandsDown
        | Yields.HangsBack -> [ AttitudeChanged(foe, Indifferent) ]
        | Yields.Goes toward
        | Yields.LosesThem toward -> [ CharacterMoved(foe, toward); TagSet(Character foe, "fled") ]
        | Yields.HoldsBack -> [])
