/// Words to a companion that the Interpreter played as the deed (#487, docs/design/word-as-deed.md): which acts the question is
/// asked about, and what its answer makes of the plan. A real act lost costs more than a wish played, so any doubt leaves the plan.
module RPGGen.Core.WordsOnly

let private names (world: World) (words: string) (id: CharacterId) =
    world.Characters.TryFind id
    |> Option.exists (fun character -> Cues.namesSomeone character.Name (Id.character id) words)

/// The parts of the player's words in which this member may be the one who acts, outside quotes.
let private partsOf (world: World) (input: string) (id: CharacterId) =
    CastChoice.told world input
    |> List.filter (fun (who, _) -> who = CastChoice.Speaker || who = CastChoice.Member id)
    |> List.map snd

/// Is the act one that words alone could have been made into: a member's, more than talk, in a part of the player's words
/// that names another member?
let asks (world: World) (input: string) (action: PlannedAction) =
    let others = world.Party |> List.filter ((<>) action.Actor)

    world.Combat.IsNone
    && List.contains action.Actor world.Party
    && not (action.Kind.IsNoRoll || action.Kind.IsImpossible)
    && partsOf world input action.Actor
       |> List.exists (fun part -> others |> List.exists (names world part))

/// The answer words: YES says that the member only speaks of it.
let words = [ "YES"; "NO" ]

/// Every order asked says clearly that the member only speaks of it.
let onlySaid (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 words "YES" odds

/// The plan with these of its acts as the words they are, with no roll. The acts of members who open no part of the player's
/// words go too, since they were made up to go with the deed, unless the player speaks as "I" or for the whole party.
let settle (world: World) (input: string) (said: PlannedAction list) (actions: PlannedAction list) =
    if said.IsEmpty then
        actions
    else
        let voice = Cues.outsideQuotes input
        let speaksForAll = Cues.firstPerson.IsMatch voice || Cues.group.IsMatch voice

        let actors =
            (said |> List.map (_.Actor >> CastChoice.Member)) @ (CastChoice.told world input |> List.map fst)

        actions
        |> List.filter (fun action -> speaksForAll || List.contains (CastChoice.Member action.Actor) actors)
        |> List.map (fun action ->
            if List.contains action said then
                { action with
                    Intent = $"{world.Characters[action.Actor].Name} only says this, and does no more: {input.Trim()}"
                    Kind = NoRoll "talking to a companion" }
            else
                action)
        |> List.distinct
