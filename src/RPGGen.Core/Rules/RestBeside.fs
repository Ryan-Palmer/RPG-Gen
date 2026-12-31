/// Rests that do not happen (#587): beside a foe that the players have just read of, and one that the words do not tell.
module RPGGen.Core.RestBeside

open System.Text.RegularExpressions

/// A foe here who can attack and whom the last page shows or brings; else the danger in play, whatever the page calls it (#582). One
/// that only the state still holds here stops nobody: play has
/// often left it behind (29 of 61 saved rests beside a foe; `spikes/mend-587/count.fsx`).
let private standing (pages: Page list) (last: Page) (world: World) =
    /// It came on that page, which may call it only "the great beast".
    let hasCome (foe: Character) =
        last.Events
        |> List.exists (function
            | CharacterCreated created -> created.Id = foe.Id
            | _ -> false)

    let isShown (foe: Character) =
        hasCome foe
        || Cues.namingWords foe.Name
           |> List.exists (fun word ->
               Regex.IsMatch(last.Narration, Cues.boundedPattern "A-Za-z0-9" word, RegexOptions.IgnoreCase))

    let foes = Encounter.foesAt world world.PartyLocation |> List.filter Dangers.mayThreaten

    foes
    |> List.tryFind isShown
    |> Option.orElseWith (fun () ->
        Dangers.live pages world
        |> Option.bind (fun danger -> foes |> List.tryFind (fun foe -> foe.Id = danger.Foe)))

/// A roll that may deal with a foe: a blow, a contest, magic, or a check of strength, craft or presence. A look round, a watch or a
/// place to lie down does nothing to it, whomever the roll is set against.
let private mayDeal (kind: ActionKind) =
    match kind with
    | TakeRest _
    | NoRoll _
    | Impossible _ -> false
    | Check(_, check, _, _, _) -> check = SkillCheck AnimalHandling || Denials.takesOrSways check
    | _ -> true

/// The foe that a rest is asked about: does it stand in the way, by the page just read and the words? Not where a member's roll may
/// deal with it first, or a member did what the foe asked (#492).
let asked (pages: Page list) (world: World) (actions: PlannedAction list) : (Character * Page) option =
    let isAsked =
        actions |> List.exists _.Kind.IsTakeRest && not (actions |> List.exists (_.Kind >> mayDeal))

    // A danger that waits for a party worn out (`Dangers.isWorn`) waits for their rest too: else a party with no way out could never end it.
    let isWaiting = Dangers.isWorn world && (Dangers.live pages world).IsSome

    if world.Combat.IsNone && isAsked && not (isWaiting || Dangers.obeyed actions) then
        List.tryLast pages
        |> Option.bind (fun last -> standing pages last world |> Option.map (fun foe -> foe, last))
    else
        None

/// YES in both orders: the foe is there, and the words neither deal with it nor leave it.
let isBarred (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES" odds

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
/// it is only told ("feels his wound close"). The caller keeps it where the page just read has a word of rest: the words may
/// take the bed that it offers, and the question does not see the page.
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
