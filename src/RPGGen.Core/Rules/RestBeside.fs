/// Rests that do not happen (#587): beside a foe the players have just read of, and one that the words do not tell.
module RPGGen.Core.RestBeside

open System.Text.RegularExpressions

/// Words by which the party may go somewhere else first: then nothing is asked, and the rest stands.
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

/// The foe that a rest is asked about: does the page just read show it threatening the party (`Dangers.threatened`)?
let asked (pages: Page list) (world: World) (input: string) (actions: PlannedAction list) : (Character * Page) option =
    if world.Combat.IsNone && actions |> List.exists _.Kind.IsTakeRest && not (leaving.IsMatch input) then
        List.tryLast pages
        |> Option.bind (fun last -> standing last world |> Option.map (fun foe -> foe, last))
    else
        None

/// Nobody rests with this foe standing there: the rest is refused with the reason, and the foe is the page's.
let refuse (foe: Character) (actions: PlannedAction list) : PlannedAction list =
    actions
    |> List.map (fun action ->
        if action.Kind.IsTakeRest then
            { action with
                Kind =
                    Impossible
                        $"nobody can rest with {foe.Name} here, ready to attack: no rest is taken and only minutes pass" }
        else
            action)

/// A rest the Interpreter read into words that hold no word of rest, where the rest question clearly says that nobody rests:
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
