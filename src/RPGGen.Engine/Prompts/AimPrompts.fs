/// What a foe wants in a fight (#399, docs/design/foe-aims.md): code's own sentence
/// for it on the page, and the note that asks the Resolver for the one line a foe says.
module RPGGen.Engine.AimPrompts

open RPGGen.Core

let private place (world: World) =
    world.Locations.TryFind world.PartyLocation |> Option.map _.Name |> Option.defaultValue "this place"

/// Code's sentence for each aim on the first page of a fight: who wants what. `wanted`: the foes still standing after the
/// round, each with the aim its kind was given.
let told (world: World) (wanted: (CharacterId * FoeAim) list) =
    let place = place world

    wanted
    |> List.groupBy snd
    |> List.map (fun (aim, foes) ->
        let distinct = foes |> List.map (fst >> Slice.name world) |> List.distinct
        // Two foes may have one name.
        let names =
            if distinct.Length = 1 && foes.Length > 1 then $"Every {distinct.Head}" else Names.joinAnd distinct

        let verb one many = if distinct.Length = 1 then one else many

        match aim with
        | FoeAim.Rob
        | FoeAim.GetAway -> $"""{names} {verb "wants" "want"} the party's money."""
        | FoeAim.DriveOff -> $"""{names} {verb "wants" "want"} the party gone from {place}."""
        | FoeAim.Guard ->
            $"""{names} {verb "stands" "stand"} guard here and {verb "wants" "want"} the party kept out."""
        | FoeAim.Feed -> $"""{names} {verb "hunts" "hunt"} for food."""
        | FoeAim.Kill -> $"""{names} {verb "wants" "want"} the party dead.""")
    |> String.concat " "

/// The most words of a foe's line.
let mostWords = 14

/// What the line may say, by what code keeps to: nobody can hand a thing over in a round, and only a foe who wants the
/// party gone lets it go.
let private says (place: string) (aim: FoeAim) =
    match aim with
    | FoeAim.Rob ->
        "means to take the party's money by force. The words gloat over it or say what it is for. They never ask for it or tell the party to hand it over, and make no bargain"
    | FoeAim.GetAway -> "has the purse and means to be gone with it. The words show that; they offer nothing"
    | FoeAim.DriveOff ->
        $"wants the party gone from {place}. The words may tell the party to go, and that nobody will follow if it does"
    | FoeAim.Guard ->
        $"keeps the party from what is watched over here. The words may tell the party to turn back, and that nobody will follow if it does"
    | FoeAim.Feed
    | FoeAim.Kill ->
        "wants the party dead. The words show why, as far as the party can know; they offer no way out and no mercy"

/// At the end of the Resolver's request on a page where a foe speaks (its schema has `Reply`).
let lineNote (world: World) (speaker: Character) (aim: FoeAim) =
    $"\n\nONE ENEMY SPEAKS: {speaker.Name} [{Id.character speaker.Id}], who {says (place world) aim}.\nReply, after the Turns: Says is what {speaker.Name} calls out in this round, in their own voice: one sentence of {mostWords} words at most, only the spoken words. No price, no promise beyond the one above, nothing about what the dice did. What the DM NOTES hold back they never say or hint at. Write nobody's spoken words in the Turns."

/// At the end of the storyteller's request on the page where the aims are chosen and no foe says it: `told`'s sentence.
let shownNote (told: string) =
    if told = "" then
        ""
    else
        $"\n\nMake plain to the reader what the enemies want, by what they do and how: {told} One short clause is enough, and the page is no longer for it."

/// While a robber of this fight has a hero's gold: code moves it, both ways.
let purseNote (world: World) (robbers: CharacterId list) =
    if robbers.IsEmpty then
        ""
    else
        let names = robbers |> List.map (Slice.name world) |> Names.joinAnd
        $"\n\nTHE STOLEN GOLD: the code has moved the gold that {names} took from a fallen hero, and gives it back when the fight is won. Write no ChangeGold and no item for it."
