/// What a foe wants in a fight (#399, docs/design/foe-aims.md): the closed question about
/// robbers, code's own sentence for it on the page, and the note that asks the Resolver for the one line a foe says.
module RPGGen.Engine.AimPrompts

open RPGGen.Core

let private place (world: World) =
    world.Locations.TryFind world.PartyLocation |> Option.map _.Name |> Option.defaultValue "this place"

let rule =
    "You help run a D&D 5e storybook game. A fight begins. You read about one kind of enemy who lives by robbing, where they are and what has just happened, and say what they are after in this fight. Such people fight for money, also when the page does not say it. Only when the page shows plainly that they are here for something else, it is that."

/// `place`: the name of the place of the fight.
let private meaning (place: string) (aim: FoeAim) =
    match aim with
    | FoeAim.Rob -> "the party's money or goods, as robbers are"
    | FoeAim.DriveOff ->
        $"something else, plainly shown: they guard {place} or a secret, or do a killing they were hired for, and want the party stopped or gone"
    | FoeAim.Feed -> "to eat"

/// What a question about a fight's foes begins with. `foes`: everyone of the one kind; `wants`: the first's aim in the arc;
/// `page`: the page before.
let scene (world: World) (foes: Character list) (wants: string option) (page: string) =
    let who =
        foes |> List.map (fun foe -> $"- {foe.Name}: {foe.Concept}") |> List.distinct |> String.concat "\n"

    let wants =
        wants
        |> Option.map (fun wants -> $"\nWhat they want in the story: {wants}")
        |> Option.defaultValue ""

    let ways = Commands.exits world |> List.map _.Label |> String.concat "; "
    let ways = if ways = "" then "" else $"\nWays out of it: {ways}"
    $"THE PAGE BEFORE THE FIGHT:\n{page}\n\nTHE PLACE: {place world}{ways}\n\nTHE ENEMY:\n{who}{wants}"

/// The question with `aims` lettered from A, in this order, after the `scene`.
let question (world: World) (foes: Character list) (wants: string option) (page: string) (aims: FoeAim list) =
    let letters = Creatures.letters aims.Length

    let options =
        List.map2 (fun letter aim -> $"- {letter}: {meaning (place world) aim}") letters aims
        |> String.concat "\n"

    let listed = String.concat " or " letters

    $"{scene world foes wants page}\n\nWhat are they after in this fight?\n{options}\nAnswer with one letter: {listed}."

/// Code's sentence for each aim on the first page of a fight: who wants what. `wanted`: the foes still standing after the
/// round, each with the aim its kind was given.
let told (world: World) (wanted: (CharacterId * FoeAim) list) =
    wanted
    |> List.groupBy (fun (foe, aim) ->
        aim, aim.IsFeed && Srd.temperament (world.Characters.TryFind foe |> Option.bind _.StatBlock) = Srd.Pack)
    |> List.map (fun ((aim, isBeast), foes) ->
        let distinct = foes |> List.map (fst >> Slice.name world) |> List.distinct
        // Two foes may have one name.
        let names =
            if distinct.Length = 1 && foes.Length > 1 then $"Every {distinct.Head}" else Names.joinAnd distinct

        let verb one many = if distinct.Length = 1 then one else many

        match aim with
        | FoeAim.Rob -> $"""{names} {verb "wants" "want"} the party's money."""
        | FoeAim.DriveOff -> $"""{names} {verb "wants" "want"} the party stopped or gone."""
        | FoeAim.Feed when isBeast -> $"""{names} {verb "hunts" "hunt"} for food."""
        | FoeAim.Feed -> $"""{names} {verb "hungers" "hunger"} for the living.""")
    |> String.concat " "

/// The most words of a foe's line, as it is asked for.
let mostWords = 14

/// The longest first sentence that is still told: Gemma does not count its words.
let longestSentence = 24

/// What the line may say, by what code keeps to: nobody can hand a thing over in a round, and only a foe who wants the
/// party gone lets it go.
let private says (place: string) (aim: FoeAim) =
    match aim with
    | FoeAim.Rob ->
        "means to take the party's money by force. The words gloat over it or say what it is for. They never ask for it or tell the party to hand it over, and make no bargain"
    | FoeAim.DriveOff ->
        $"wants the party stopped or gone from {place}. The words may tell the party to go, and that nobody will follow if it does"
    | FoeAim.Feed ->
        "wants the party dead. The words show why, as far as the party can know; they offer no way out and no mercy"

/// What the last words of a foe may say who gives up or runs in this round.
let private saysLast (aim: FoeAim) (how: LeftHow) =
    let came =
        match aim with
        | FoeAim.Rob -> "came for the party's money"
        | FoeAim.DriveOff -> "wanted the party stopped or gone"
        | FoeAim.Feed -> "wanted the party dead"

    match how with
    | LeftHow.Paid ->
        "has the party's gold now and fights no more. The words mock the party or are pleased with the gold. They ask for nothing more, and offer and promise nothing"
    | LeftHow.Fled ->
        $"{came}, but is hurt and runs from the fight in this round. The words are called back over the shoulder, and show what they came for or why they run. They offer and promise nothing"
    | LeftHow.Yielded ->
        $"{came}, but is hurt and gives up in this round. The words show what they came for, and that it is not worth dying for. They offer and promise nothing"

/// At the end of the Resolver's request on a page where a foe speaks (its schema has `Reply`). `quits`: how it goes out of
/// the fight in this round, if it does. `asks`: the gold that the speaker asks for in it (#531).
let lineNote (world: World) (speaker: Character) (aim: FoeAim) (quits: LeftHow option) (asks: int option) =
    let says =
        match quits, asks with
        | Some how, _ -> saysLast aim how
        | None, Some gold ->
            $"asks the party for {Gold.words gold} and will leave once it is paid. The words ask for that sum, {Gold.words gold}, and for no other"
        | None, None -> says (place world) aim

    let price = if asks.IsSome then "No other price" else "No price"

    $"\n\nONE ENEMY SPEAKS: {speaker.Name} [{Id.character speaker.Id}], who {says}.\nReply, after the Turns: Says is what {speaker.Name} calls out in this round, in their own voice: one sentence of {mostWords} words at most, only the spoken words. {price}, no promise beyond the one above, nothing about what the dice did. What the DM NOTES hold back they never say or hint at. Write nobody's spoken words in the Turns."

/// At the end of the storyteller's request on the page where the aims are chosen and no foe says it: `told`'s sentence.
let shownNote (told: string) =
    if told = "" then
        ""
    else
        $"\n\nMake plain to the reader what the enemies want, by what they do and how: {told} One short clause is enough, and the page is no longer for it."
