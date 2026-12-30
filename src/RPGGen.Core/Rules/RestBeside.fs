/// Rests that do not happen (#587): beside a foe the players have just read of, and one that the words do not tell.
module RPGGen.Core.RestBeside

open System.Text.RegularExpressions

/// Words by which the party goes somewhere else first. Where it then rests is the page's to tell.
let private leaving =
    Regex(
        @"\b(go(es)?|walks?|heads?|leaves?|withdraws?|retreats?|returns?|flees?|runs?|rides?|climbs?|away|back (to|up|down|into)|somewhere|elsewhere|out of (sight|reach))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// A foe here who can attack and whom the last page shows. One that only the state still holds here stops nobody: play has
/// often left it behind (29 of 61 saved rests beside a foe; `spikes/mend-587/count.fsx`).
let private standing (last: Page) (world: World) =
    let isShown (foe: Character) =
        Cues.namingWords foe.Name
        |> List.exists (fun word ->
            Regex.IsMatch(last.Narration, Cues.boundedPattern "A-Za-z0-9" word, RegexOptions.IgnoreCase))

    Encounter.foesAt world world.PartyLocation
    |> List.filter Dangers.mayThreaten
    |> List.tryFind isShown

/// Nobody rests with a foe standing there: the rest is refused with the reason, and the foe is the page's.
let refuse (pages: Page list) (world: World) (input: string) (actions: PlannedAction list) : PlannedAction list =
    let foe =
        if world.Combat.IsNone && actions |> List.exists _.Kind.IsTakeRest && not (leaving.IsMatch input) then
            List.tryLast pages |> Option.bind (fun last -> standing last world)
        else
            None

    match foe with
    | None -> actions
    | Some foe ->
        actions
        |> List.map (fun action ->
            if action.Kind.IsTakeRest then
                { action with
                    Kind =
                        Impossible
                            $"nobody can rest with {foe.Name} here, ready to attack: no rest is taken and only minutes pass" }
            else
                action)

/// A rest the Interpreter read into words that hold no word of rest, where the rest question does not clearly say that somebody rests:
/// it is only told ("feels his wound close"). With a word of rest it stays: a lost night costs more than one too many.
let unsaid (isNo: bool) (input: string) (actions: PlannedAction list) : PlannedAction list =
    if isNo && not (Cues.rest.IsMatch input) then
        actions
        |> List.map (fun action ->
            if action.Kind.IsTakeRest then
                { action with
                    Kind = NoRoll "no rest is taken: the words tell of none" }
            else
                action)
    else
        actions
