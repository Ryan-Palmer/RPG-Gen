/// The fake engine's companion (#224), for the Party tab and Playwright: a turn whose words say that Wren joins brings
/// her into the party, and one that says that Wren parts sends her off; one that says she arrives only brings her. The
/// `/recruit` command is the real one with fixed dice: a 1 for Intimidation, which nobody here gives in to, else a 20. Every state change comes from Core
/// (`Decide.newNpc`, `Companions.join`, `Companions.leave`), so the pages fold like real ones. Biscuit (a stray made as a
/// commoner) and a Grey Wolf do the same as animals (#319): food wins them over, and nothing else does. "A stranger arrives"
/// brings somebody whom the page shows by his look alone (Core `Strangers`), and "the stranger tells" a page that names him.
module RPGGen.Server.FakeCompanion

open System
open RPGGen.Core

let private wren = CharacterId "wren"
let private biscuit = CharacterId "biscuit"
let private stranger = CharacterId "tobias-reed"

let private guests: Map<CharacterId, NewCharacter> =
    Map
        [ wren,
          { Name = "Wren"
            Pronouns = Some Pronouns.She
            Concept = "a ferrywoman who lost her boat"
            Visual = "a lean woman with cropped grey hair and a patched oilskin coat"
            Description = "salt-stained and watchful"
            StatBlock = None
            Attitude = Friendly
            Place = Place "here"
            Carrying = [ "Storm Lantern" ] }
          biscuit,
          { Name = "Biscuit"
            Pronouns = Some Pronouns.It
            Concept = "a hungry stray dog"
            Visual = "a small rough-coated brown dog with one torn ear"
            Description = "thin and hopeful"
            StatBlock = None
            Attitude = Indifferent
            Place = Place "here"
            Carrying = [] }
          stranger,
          { Name = "Tobias Reed"
            Pronouns = Some Pronouns.He
            Concept = "a man who waits for somebody"
            Visual = "a gaunt man in a grey wool coat"
            Description = "he watches the road and says little"
            StatBlock = None
            Attitude = Indifferent
            Place = Place "here"
            Carrying = [] }
          CharacterId "grey-wolf",
          { Name = "Grey Wolf"
            Pronouns = Some Pronouns.It
            Concept = "a lone wolf"
            Visual = "a lean grey wolf"
            Description = "wary, at the edge of the light"
            StatBlock = Some "wolf"
            Attitude = Indifferent
            Place = Place "here"
            Carrying = [] } ]

let private says (word: string) (input: string) = input.Contains(word, StringComparison.OrdinalIgnoreCase)

/// The guest the words name.
let private meant (input: string) =
    guests
    |> Map.tryFindKey (fun who guest -> says (if who = stranger then "stranger" else guest.Name) input)

/// What the page tells of the stranger, after its canned words.
let words (input: string) =
    if says "a stranger arrives" input then
        "\n\nA gaunt man in a grey wool coat stood by the path and watched them come."
    elif says "the stranger tells" input then
        "\n\n\"Tobias Reed,\" said the man in the grey wool coat. \"That is my name, since you ask.\""
    else
        ""

let private arrives (world: World) (who: CharacterId) =
    if world.Characters.ContainsKey who then
        []
    else
        Decide.newNpc world guests[who] world.PartyLocation who

/// The class of a person who joins, or the block of the stray.
let private joinKey (who: CharacterId) = if who = biscuit then "mastiff" else "ranger"

/// Words that ask Wren to join are asked about first, as in the real pipeline.
let offers (players: World) (input: string) =
    meant input
    |> Option.filter (fun who -> says "will you join us" input && players.Characters.ContainsKey who)

/// The events the player's words ask for: none for any other turn, or when Core refuses them.
let events (world: World) (input: string) : Event list =
    let change (before: World) (who: CharacterId) (rule: World -> Character -> Lookup.Checked<Event list>) =
        before.Characters.TryFind who
        |> Option.map (rule before >> Result.defaultValue [])
        |> Option.defaultValue []

    match meant input with
    | Some who when says "arrives" input -> arrives world who
    | Some who when says "joins" input ->
        let arriving = arrives world who
        let here = Evolve.fold world arriving

        arriving @ change here who (fun world person -> Companions.join world (joinKey who) person)
    | Some who when says "parts" input ->
        change world who (fun world person -> Companions.leave world Indifferent person)
    // The party's prisoner (docs/design/bound.md), until the ropes are cut.
    | Some who when says "tie up" input -> change world who (fun _ _ -> Ok [ BoundSet(who, true) ])
    | Some who when says "cut the ropes" input -> change world who (fun _ _ -> Ok [ BoundSet(who, false) ])
    | _ -> []

/// The `/recruit` turn's page: its roll, and what comes of it.
let recruited (world: World) (ask: Recruit.Ask) (page: Page) =
    let person = world.Characters[ask.Who]

    let action, wins =
        if person.Id = biscuit || World.isAnimal person then
            Recruit.winning world ask, ask.Food
        else
            Recruit.action world ask (Some Recruit.Persuadable), ask.Skill <> Intimidation

    let dice = List.replicate 2 (if wins then 20 else 1)
    let mechanics = Mechanics.run (Rng.fixedRolls dice) world [ action ]

    let settled =
        match Recruit.reply action mechanics.Rolls with
        | Recruit.Joins -> Companions.join world (joinKey person.Id) person |> Result.defaultValue []
        | _ -> [ Recruit.refused world person ]

    { page with
        Actions = [ action ]
        Rolls = mechanics.Rolls
        Events = page.Events @ settled }
