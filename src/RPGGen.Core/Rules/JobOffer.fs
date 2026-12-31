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

/// The jobs on offer on page `page` that nobody has told the party of, oldest first, each from somebody who can speak now. `world`: before the page.
let untold (world: World) (page: int) : Offer list =
    SideQuests.offered world page
    |> List.choose (fun hook ->
        match hook.Holder, hook.Place with
        | ContactPerson who, Some place when not place.Told && Sheet.canAct world.Characters[who] ->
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

let private otherWork =
    let work = @"(?:work|jobs?|tasks?|errands?|labou?r)"

    Regex(
        $@"\b(?:(?:any|some|other|another|more|further|different|odd|side)\s+(?:\w+\s+)?{work}|for\s+(?:work|jobs|errands|hire)"
        + $@"|(?:who|(?:any|some)(?:one|body))\s+else\b[^.?!]*\b(?:{work}|hands?|help|needs?|hiring|pays?|trouble)"
        + @"|(?:what|(?:any|some)thing)\s+else\s+(?:is\s+there(?!\s+to\s+know)|needs|to\s+do|for\s+us|(?:that\s+)?we\s+(?:can|could)\s+do))\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The words may look for more work than a job that is on offer already. "What does it pay?" and "We will do it" are about
/// that one, though the work question, which sees the words alone, says yes to both (#553).
let maySeekOther (input: string) = otherWork.IsMatch input

/// The party stands where it was told this job. `now`: the world after `pages`.
let private isToldHere (pages: Page list) (now: World) (hook: Hook) =
    pages
    |> List.tryFindIndex (Evolve.pageEvents >> List.contains (JobTold hook.Key))
    |> Option.exists (fun index -> (Evolve.ofPages (List.truncate (index + 1) pages)).PartyLocation = now.PartyLocation)

/// May the party take this job, told before, on a page with these words? One of a companion comes along everywhere, so away from where it was told
/// it is asked about only when the words name them or tell its goal: a job turned down is not asked about on every page. `pages`: before the page.
let mayBeTaken (pages: Page list) (input: string) (hook: Hook) =
    let world = Evolve.ofPages pages

    match hook.Holder with
    | ContactPerson who when List.contains who world.Party ->
        Cues.namesSomeone world.Characters[who].Name (Id.character who) input
        || SideQuests.tellsGoal hook.Goal input
        || isToldHere pages world hook
        // The answer to the page just read.
        || List.tryLast pages
           |> Option.exists (fun page -> Cues.namesSomeone world.Characters[who].Name (Id.character who) page.Beat)
    | _ -> true

/// A job that the party was told of and has not taken, as the players heard it.
type Heard =
    {
        /// Not for the players until a page has named them.
        Who: CharacterId
        Asker: string
        Goal: string
        /// As it was told: the pay goes by the party's level, and they may have gained one since.
        Pay: string
    }

/// The jobs that the players know of and have not taken, oldest first: one that is taken stands among the quests, with its pay.
let heard (pages: Page list) : Heard list =
    let now = Evolve.ofPages pages

    pages
    |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    |> List.tail
    |> List.zip pages
    |> List.collect (fun (page, after) ->
        Evolve.pageEvents page
        |> List.choose (function
            | JobTold key ->
                now.Hooks
                |> List.tryFind (fun hook -> hook.Key = key && hook.Taken.IsNone)
                |> Option.bind (fun hook ->
                    match hook.Holder with
                    | ContactPerson who ->
                        World.tryCharacter who now
                        |> Option.map (fun asker ->
                            { Who = who
                              Asker = asker.Name
                              Goal = hook.Goal
                              Pay = SideQuests.payWords after hook.Pay })
                    | ContactPlace _ -> None)
            | _ -> None))
    |> List.distinct

/// The jobs told before whose asker is elsewhere in the log, when the words name them or tell the goal: the page may have had them shout it
/// after a party that was leaving, and the party then says yes to them, or simply does the job (story of 31 Dec: agreed, done and paid, and never a quest).
let answeredAway (world: World) (page: int) (input: string) : Hook list =
    SideQuests.knownAway world page
    |> List.filter (fun hook ->
        SideQuests.tellsGoal hook.Goal input
        || (match hook.Holder with
            | ContactPerson who -> Cues.namesSomeone world.Characters[who].Name (Id.character who) input
            | ContactPlace _ -> false))

/// Somebody here has told a job, and the party's words may be the answer to it. The job of one who has joined them goes along
/// (docs/design/story-read.md), so it waits only in the place where it was told, or when `input` is said to them: another town has work of its own.
let isWaitedFor (pages: Page list) (input: string) =
    let world = Evolve.ofPages pages

    let isSpokenTo (person: Character) =
        Cues.namesSomeone person.Name (Id.character person.Id) (Cues.insideQuotes input)
        || Cues.namingWords person.Name
           |> List.exists (fun word -> Regex.IsMatch(input, $@"\b{Regex.Escape word}\s*,", RegexOptions.IgnoreCase))
        // A member's name is read as the one who acts, so they are no member here.
        || (match
                Addressed.answerers
                    { world with
                        Party = List.except [ person.Id ] world.Party }
                    [ person ]
                    input
            with
            | Addressed.Only people -> not people.IsEmpty
            | _ -> false)

    let waits (who: CharacterId) =
        not (List.contains who world.Party)
        || isSpokenTo world.Characters[who]
        || world.Hooks
           |> List.exists (fun hook ->
               hook.Holder = ContactPerson who && hook.Taken.IsNone && isToldHere pages world hook)

    JobPayment.onOffer world |> List.exists (fst >> waits)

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

let private number =
    Regex($@"\b{Text.number}\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private namesPay (offer: Offer) (text: string) =
    offer.Gold = 0
    || number.Matches text |> Seq.exists (fun found -> Text.numberOf found.Value = Some offer.Gold)

/// What the text leaves out of the job, in code's words; None when it tells what is asked and what it pays.
let missing (offer: Offer) (text: string) : string option =
    if not (SideQuests.tellsGoal offer.Goal text) then
        Some $"{offer.Asker.Name} has a job for the party. {offer.Goal} {offer.Pay}"
    elif not (namesPay offer text) then
        Some offer.Pay
    else
        None

/// Every word of the job that its asker may say aloud.
let words (offer: Offer) = $"{offer.Asker.Name}. {offer.Goal} {offer.Why} {offer.Pay}"
