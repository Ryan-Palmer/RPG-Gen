/// A job is told by whoever has it, once, when the party speaks to them or looks for work (#334,
/// docs/design/jobs-in-play.md section 4i). Code chooses who tells which, before the dice, and sees that the page tells it.
module RPGGen.Core.JobOffer

open System.Text.RegularExpressions

type Offer =
    {
        Job: HookKey
        Asker: Character
        /// What is asked.
        Goal: string
        /// The asker's own reason.
        Why: string
        /// In whole gold, for the party; 0 for none.
        Gold: int
        Pay: string
    }

/// The jobs on offer on page `page` that nobody has told the party of, oldest first. `world`: before the page.
let untold (world: World) (page: int) : Offer list =
    SideQuests.offered world page
    |> List.choose (fun hook ->
        match hook.Holder, hook.Place with
        | ContactPerson who, Some place when not place.Told ->
            Some
                { Job = hook.Key
                  Asker = world.Characters[who]
                  Goal = hook.Goal
                  Why = place.Why
                  Gold = SideQuests.gold world hook.Pay
                  Pay = SideQuests.payWords world hook.Pay }
        | _ -> None)

/// Who may be asked for work, by the player's words.
type Asked =
    /// They are spoken to by name.
    | Of of Offer
    /// Their names are in the words, which may only speak of them: the one named first comes first.
    | Perhaps of Offer list
    /// No one with a job is named.
    | NoOne

/// Where the text first names this person.
let private firstNamed (text: string) (person: Character) =
    Cues.namingWords person.Name
    |> List.choose (fun word ->
        let found = Regex.Match(text, $@"\b{Regex.Escape word}", RegexOptions.IgnoreCase)
        if found.Success then Some found.Index else None)
    |> function
        | [] -> text.Length
        | places -> List.min places

/// Whom of those with a job the words are put to. `players`: the world as the players know it; `company`: whom they see here.
let asked (players: World) (company: Character list) (offers: Offer list) (input: string) : Asked =
    let named =
        offers
        |> List.filter (fun offer -> Cues.namesSomeone offer.Asker.Name (Id.character offer.Asker.Id) input)
        |> List.sortBy (_.Asker >> firstNamed input)

    let isOneOf (people: Character list) offer = people |> List.exists (fun person -> person.Id = offer.Asker.Id)

    if named.IsEmpty then
        NoOne
    else
        let people = company @ (named |> List.map _.Asker) |> List.distinctBy _.Id

        match Addressed.answerers players people input with
        | Addressed.Only people ->
            match named |> List.filter (isOneOf people) with
            | first :: _ -> Of first
            | [] -> NoOne
        | Addressed.Perhaps _
        | Addressed.AnyoneHere -> Perhaps named

/// A page on which the party strikes or grapples is no talk about work.
let isTalk (actions: PlannedAction list) =
    actions
    |> List.forall (fun action ->
        match action.Kind with
        | Attack _
        | Contest _ -> false
        | _ -> true)

/// Words that want more of the talk than an answer: to press, to flatter, to trick, to see through somebody.
let private presses =
    Regex(
        @"\b(?:press(?:es|ing)?|haggl\w*|bargain\w*|negotiat\w*|persua\w*|convinc\w*|coax\w*|charm\w*|flatter\w*|impress\w*|beg(?:s|ging)?|plead\w*|threat\w*|intimidat\w*|bull(?:y|ies|ying)|demand\w*|insist\w*|li(?:e|es|ed|ar)|lying|bluff\w*|pretend\w*|trick\w*|deceiv\w*|boast\w*|sing(?:s|ing)?|perform\w*|gaug(?:e|es|ing)|judg(?:e|es|ing)|insight|(?:higher|better|double|more|extra)\s+(?:pay|price|coin|gold|money|reward))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private isSocial =
    function
    | SkillCheck(Persuasion | Deception | Intimidation | Performance | Insight) -> true
    | _ -> false

/// Asking for work needs no dice: a roll of talk stays only where the player's words press, flatter or see through somebody.
let settled (input: string) (actions: PlannedAction list) =
    if presses.IsMatch input then
        actions
    else
        actions
        |> List.map (fun action ->
            match action.Kind with
            | Check(_, check, _, _, _) when isSocial check ->
                { action with
                    Kind = NoRoll "asking needs no dice" }
            | _ -> action)

/// The share of the goal's own words that a page must have to have told it.
let private enough = 0.4

let private ownWords (text: string) = Pacing.words text |> Array.filter (fun word -> word.Length > 3) |> Set.ofArray

let private number =
    Regex($@"\b{Text.number}\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private namesPay (offer: Offer) (text: string) =
    offer.Gold = 0
    || number.Matches text |> Seq.exists (fun found -> Text.numberOf found.Value = Some offer.Gold)

let private tellsGoal (offer: Offer) (text: string) =
    let goal = ownWords offer.Goal
    let there = Set.intersect goal (ownWords text)
    float there.Count >= enough * float goal.Count

/// What the text leaves out of the job, in code's words; None when it tells what is asked and what it pays.
let missing (offer: Offer) (text: string) : string option =
    if not (tellsGoal offer text) then
        Some $"{offer.Asker.Name} has a job for the party. {offer.Goal} {offer.Pay}"
    elif not (namesPay offer text) then
        Some offer.Pay
    else
        None

/// Every word of the job that its asker may say aloud.
let words (offer: Offer) = $"{offer.Asker.Name}. {offer.Goal} {offer.Why} {offer.Pay}"
