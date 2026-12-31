/// Parting read from the page (#224, docs/design/companions.md section 6): whom the companion questions are asked about,
/// their answer words, and the ops their verdicts make; and the class someone takes up as they join. Joining is not read
/// from the page: that question failed its gate (section 10). The Resolver never writes these ops: it rarely
/// uses a rare choice, and a question read from the beat moves the party better too (PartyMove).
module RPGGen.Core.CompanionCheck

let yesNo = [ "YES"; "NO" ]

/// How a companion who has parted stands to the party. No two share a two-letter prefix (Llm.parseOdds).
let terms = [ "FRIEND"; "STRANGER"; "ENEMY" ]

let private threshold = 0.8

/// YES in every order, by at least the threshold. Any missing odds, or a split, is no.
let isYes (odds: Map<string, float> option list) = Odds.allAtLeast threshold yesNo "YES" odds

/// The terms every order gives most of the odds; None when they are unclear.
let partingTerms (odds: Map<string, float> option list) = Odds.verdict 0.5 terms odds

/// The attitude they part with: Indifferent when the terms are unclear.
let partingAttitude (odds: Map<string, float> option list) =
    match partingTerms odds with
    | Some "FRIEND" -> Friendly
    | Some "ENEMY" -> Hostile
    | _ -> Indifferent

/// The class someone takes up as they join: the SRD's twelve, as the model picks one.
type Calling =
    | Barbarian
    | Bard
    | Cleric
    | Druid
    | Fighter
    | Monk
    | Paladin
    | Ranger
    | Rogue
    | Sorcerer
    | Warlock
    | Wizard

/// The model's pick, a small JSON answer.
type Choice = { Class: Calling }

/// The animals a stray may be (#319, docs/design/animals.md), in a reader's words.
type Beast =
    | Dog
    | Cat
    | Horse
    | Mule
    | Goat
    | Raven
    | Hawk
    | Rat
    | Wolf
    | Bear

let beasts = [ Dog; Cat; Horse; Mule; Goat; Raven; Hawk; Rat; Wolf; Bear ]

/// The model's pick, a small JSON answer.
type Likeness = { Animal: Beast }

/// Its stat block (`World.animals`).
let blockKey (beast: Beast) =
    match beast with
    | Dog -> "mastiff"
    | Cat -> "cat"
    | Horse -> "riding-horse"
    | Mule -> "mule"
    | Goat -> "goat"
    | Raven -> "raven"
    | Hawk -> "hawk"
    | Rat -> "giant-rat"
    | Wolf -> "wolf"
    | Bear -> "brown-bear"

/// Whether someone the party asks along may be an animal made without its stat block: a commoner with no class. Anyone else
/// is known by their block.
let mayBeStray (person: Character) = person.Class.IsNone && person.StatBlock |> Option.forall ((=) Srd.commoner.Key)

let natures = [ "PERSON"; "ANIMAL" ]

/// ANIMAL in every order, by at least the threshold: any doubt is a person.
let isAnimal (odds: Map<string, float> option list) = Odds.allAtLeast threshold natures "ANIMAL" odds

let classKey (calling: Calling) = (string calling).ToLowerInvariant()

/// The companions to ask about on a page that is not a fight's: those it names who may leave. `text`: the player's line
/// and the beat (a beat may say only "the captain"); being named only means being asked about, and the question reads the
/// beat alone. One the answer moved or turned (`held`: Mechanics.shapeMoves) is asked about too, named or not. `after`:
/// the world after the page's answer.
let asked (after: World) (ops: Op list) (held: Op list) (text: string) : Character list =
    if ops |> List.exists _.IsStartFight then
        []
    else
        let isHeld (character: Character) =
            held
            |> List.exists (function
                | MoveCharacter(who, _)
                | SetAttitude(who, _) -> who = character.Id
                | _ -> false)

        Companions.leavable after
        // Whoever stays because they were told to wait does not part (#582).
        |> List.filter (fun member' ->
            not (Escorted.isWaiting after member') && (Recruit.isNamed text member' || isHeld member'))

/// The word for a party animal that players use for it ("the mule"), when it has one of the joining animals' blocks.
let private kindWord (person: Character) =
    beasts
    |> List.tryFind (fun beast -> World.isAnimal person && person.StatBlock = Some(blockKey beast))
    |> Option.map (string >> _.ToLowerInvariant())

/// The companions whom the player's words may send away (#604): those who may leave and whom the words name, an animal
/// also by its kind. Being named only means being asked about, so a part of the name will do (`Escorted.isMeant`).
let maySend (world: World) (input: string) : Character list =
    let words = Cues.words input

    Companions.leavable world
    |> List.filter (fun member' ->
        Recruit.isNamed input member'
        || Escorted.isMeant world input member'
        || kindWord member' |> Option.exists words.Contains)

/// The partings that close the page, for what must know of them before they are written: a journey's page would lose them.
let leaving (sent: CharacterId list) : Event list = sent |> List.map (fun who -> CompanionLeft(who, Friendly, []))

/// How the question calls them: "Bess the mule", "Hilde the paladin".
let calledFully (person: Character) =
    match kindWord person |> Option.orElse person.Class |> Option.orElse person.StatBlock with
    | Some key -> $"{person.Name} the {key.Replace('-', ' ')}"
    | None -> person.Name

/// Of what somebody had on joining, the things that were a party member's before they were anybody else's (a captor who
/// took Mira's sword, a mule that was loaded first): not their own, so a parting takes none of it out of the party's hands.
/// `world`: with them in the party.
let partysOwn (pages: Page list) (world: World) (who: CharacterId) : Event list =
    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    let isPartys (id: ItemId) =
        worlds
        |> List.tryPick (fun world ->
            world.Items.TryFind id
            |> Option.bind (World.keeperOf world)
            |> Option.map (fun keeper -> keeper <> who && List.contains keeper world.Party))
        |> Option.defaultValue false

    match world.Characters[who].Brought |> Option.defaultValue Set.empty |> Set.filter isPartys with
    | things when things.IsEmpty -> []
    | things -> [ BroughtGiven(who, Set.toList things) ]

/// Why a held op was not carried out: nobody parted by it.
let stayed = "the companion stays with the party"

/// Is this refusal a held op nobody parted by? Core never judged it, so it is no op rejection.
let isStay (refusal: Rejection) = refusal.Errors = [ stayed ]

/// The held ops nobody parted by, as refusals for the page: without them a parting the question missed leaves no trace.
/// `world`: after the question. `refused`: the page's refusals, which may name a held op already.
let unsettled (world: World) (refused: Rejection list) (held: Op list) : Rejection list =
    held
    |> List.filter (fun op ->
        match op with
        | MoveCharacter(who, _)
        | SetAttitude(who, _) ->
            world.Characters.TryFind who |> Option.exists _.Joined.IsSome
            && not (refused |> List.exists (fun refusal -> refusal.Op = op))
        | _ -> false)
    |> List.map (fun op -> { Op = op; Errors = [ stayed ] })

/// Does this refusal say that a companion question was asked, or what it could have led to? The DM screen shows it only
/// with the spoilers.
let tells (refusal: Rejection) =
    match refusal.Op with
    | LeaveParty _ -> true
    | _ -> isStay refusal

/// The party as the questions are told it: each member but the person asked about, by name and class ("Hilde the
/// paladin"), since a beat may call them only "the paladin".
let partyBeside (world: World) (who: CharacterId) =
    world.Party
    |> List.filter ((<>) who)
    |> List.choose world.Characters.TryFind
    |> List.map (fun member' ->
        match member'.Class |> Option.orElse member'.StatBlock with
        | Some key -> $"{member'.Name} the {key.Replace('-', ' ')}"
        | None -> member'.Name)

/// The ops that see someone off, each applied on its own: they part where the page ends, then go where the Resolver's
/// answer sent them, if it did (`held`). Should Core refuse the move, they have parted all the same.
let leaveOps (held: Op list) (attitude: Attitude) (person: Character) =
    [ LeaveParty(person.Id, attitude)
      yield!
          held
          |> List.filter (function
              | MoveCharacter(who, _) -> who = person.Id
              | _ -> false)
          |> List.tryLast
          |> Option.toList ]
