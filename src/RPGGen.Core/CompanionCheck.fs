/// Joining and parting read from the page (#224, docs/design/companions.md section 6): whom the companion questions
/// are asked about, their answer words, and the ops their verdicts make. The Resolver never writes these ops: it rarely
/// uses a rare choice, and a question read from the beat moves the party better too (PartyMove).
module RPGGen.Core.CompanionCheck

let yesNo = [ "YES"; "NO" ]

/// How a companion who has parted stands to the party. No two share a two-letter prefix (Llm.parseOdds).
let terms = [ "FRIEND"; "STRANGER"; "ENEMY" ]

let private threshold = 0.8

/// YES in every order, by at least the threshold. Any missing odds, or a split, is no.
let isYes (odds: Map<string, float> option list) = Odds.allAtLeast threshold yesNo "YES" odds

/// The attitude they part with: the terms every order gives most of the odds, else Indifferent.
let partingAttitude (odds: Map<string, float> option list) =
    match Odds.verdict 0.5 terms odds with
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
/// means being asked about, and the question reads the beat alone. `before`: the world the page's answer started from, `after`: the world after it. Someone the
/// party left where it stood still counts as here: "come with us" and the setting off are often one page.
let asked (before: World) (after: World) (ops: Op list) (text: string) : Asked =
    if ops |> List.exists _.IsStartFight then
        { Joining = []; Parting = [] }
    else
        let named (character: Character) = PlayersView.named character.Name text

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
          Parting = Companions.leavable after |> List.filter named }

/// The ops that bring someone in: after the party first, if it has moved on without them.
let joinOps (after: World) (classKey: string) (person: Character) =
    [ if after.Characters[person.Id].Location <> after.PartyLocation then
          MoveCharacter(person.Id, Place(Id.location after.PartyLocation))
      JoinParty(person.Id, classKey) ]

/// The ops that see someone off. When the party moved on this page they stay where it set out from, unless they have
/// turned on it.
let leaveOps (before: World) (after: World) (attitude: Attitude) (person: Character) =
    [ LeaveParty(person.Id, attitude)
      if attitude <> Hostile && before.PartyLocation <> after.PartyLocation then
          MoveCharacter(person.Id, Place(Id.location before.PartyLocation)) ]
