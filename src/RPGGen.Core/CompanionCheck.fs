/// Joining and parting read from the page (#224, docs/design/companions.md section 6): whom the companion questions
/// are asked about, their answer words, and the ops their verdicts make. The Resolver never writes these ops: it rarely
/// uses a rare choice, and a question read from the beat moves the party better too (PartyMove).
module RPGGen.Core.CompanionCheck

let yesNo = [ "YES"; "NO" ]

/// The joining question's answers. CLAIM gives a claim somewhere to go: others count them in, but nothing they do shows
/// it. Only YES brings anyone in. Each is one token to Gemma: a word split after its first letter ("T", "OLD") would lose
/// its odds (Llm.parseOdds), and YES would look the stronger for it.
let joinWords = [ "YES"; "CLAIM"; "NO" ]

/// How a companion who has parted stands to the party. No two share a two-letter prefix (Llm.parseOdds).
let terms = [ "FRIEND"; "STRANGER"; "ENEMY" ]

let private threshold = 0.8

/// YES in every order, by at least the threshold, among the `words` offered. Any missing odds, or a split, is no.
let isYes (words: string list) (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "YES" odds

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

let classKey (calling: Calling) = (string calling).ToLowerInvariant()

type Asked =
    { Joining: Character list
      Parting: Character list }

/// Whom to ask about on a page that is not a fight's: the people it names who may join now, and the companions it
/// names who may leave. `text`: the player's line and the beat (a beat may say only "the captain"); being named only
/// means being asked about, and the question reads the beat alone. A companion the answer moved or turned (`held`:
/// Mechanics.shapeMoves) is asked about too, named or not. `before`: the world the page's answer started from,
/// `after`: the world after it. Someone the party left where it stood still counts as here: "come with us" and the
/// setting off are often one page.
let asked (before: World) (after: World) (ops: Op list) (held: Op list) (text: string) : Asked =
    if ops |> List.exists _.IsStartFight then
        { Joining = []; Parting = [] }
    else
        let named (character: Character) = PlayersView.named character.Name text

        let isHeld (character: Character) =
            held
            |> List.exists (function
                | MoveCharacter(who, _)
                | SetAttitude(who, _) -> who = character.Id
                | _ -> false)

        let alongside =
            { after with
                Characters =
                    after.Characters
                    |> Map.map (fun _ character ->
                        if character.Kind = NonPlayer && character.Location = before.PartyLocation then
                            { character with
                                Location = after.PartyLocation }
                        else
                            character) }

        { Joining = Companions.joinable alongside |> List.filter named
          Parting = Companions.leavable after |> List.filter (fun member' -> named member' || isHeld member') }

/// Why a held op was not carried out: nobody parted by it.
let stayed = "the companion stays with the party"

/// Why the rest of a group went with the op Core refused.
let undone = "undone with the refused op beside it"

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
    | JoinParty _
    | LeaveParty _ -> true
    | _ -> isStay refusal || refusal.Errors = [ undone ]

/// The party as the questions are told it: each member but the person asked about, by name and class ("Hilde the
/// paladin"), since a beat may call them only "the paladin".
let partyBeside (world: World) (who: CharacterId) =
    world.Party
    |> List.filter ((<>) who)
    |> List.choose world.Characters.TryFind
    |> List.map (fun member' ->
        match member'.Class with
        | Some key -> $"{member'.Name} the {key}"
        | None -> member'.Name)

/// The ops that bring someone in: after the party first, if it has moved on without them.
let joinOps (after: World) (classKey: string) (person: Character) =
    [ if after.Characters[person.Id].Location <> after.PartyLocation then
          MoveCharacter(person.Id, Place(Id.location after.PartyLocation))
      JoinParty(person.Id, classKey) ]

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
