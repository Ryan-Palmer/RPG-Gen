/// Questions at the table (#120) about what code knows for sure: the jobs with their state and pay, the people met and where they were
/// last seen, a hero's skills, and what `Ask` answers from the sheets. A question may ask several things at once ("what jobs do we
/// have, is there an inn near here, and who have we met?"): code answers the parts it knows, and the DM is asked the rest.
/// A part counts only when every word of it is known here, so any doubt is the DM's. Only what the players know is told
/// (docs/design/ask-knows.md).
module RPGGen.Core.AskKnown

open System
open System.Text.RegularExpressions

/// Somebody the party has met, as the page's list of people has them.
type Met =
    {
        Id: CharacterId
        Name: string
        /// Where the party last saw them.
        Place: string
        /// With the party now.
        IsHere: bool
        IsDead: bool
    }

/// What code makes of a question.
type Answered =
    {
        /// The parts that code answers: each as it was asked, and the answer.
        Parts: (string * string) list
        /// What is left for the DM, in the player's words; None when code has answered all of it.
        Rest: string option
    }

type private JobState =
    | Offered
    | Open
    | Done
    | Failed

type private Job =
    {
        Title: string
        Asker: Character option
        Goal: string
        /// What it pays, in a sentence; "" when nobody has named a pay.
        Pay: string
        State: JobState
    }

// ---------- The parts of a question ----------

let private asking = "what|which|who|whom|where|how|is|are|do|does|did|have|has|can|will|when|why|any"

let private seams =
    Regex(
        $@"\s*[?;]+\s*(?:and\s+)?|\s*,\s*(?:and\s+)?(?=(?:{asking})\b)|\s+and\s+(?=(?:{asking})\b)",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Words that only call the DM: "hey DM, wait, ...".
let private isCall (part: string) =
    Regex.IsMatch(
        part,
        @"^(?:\W*\b(?:dm|gm|ok|okay|hey|hi|hello|oh|well|so|and|please|wait|sorry|a|one|quick|question)\b)*\W*$",
        RegexOptions.IgnoreCase
    )

let private partsOf (question: string) =
    seams.Split question
    |> Array.map _.Trim(' ', '.', ',', '!')
    |> Array.filter (isCall >> not)
    |> Array.toList

let private wordsOf (text: string) =
    Regex.Matches(text.ToLowerInvariant(), @"\p{L}+(?:['-]\p{L}+)*") |> Seq.map _.Value |> Seq.toList

let private words (text: string) =
    text.Split([| ' '; '\n'; '\r' |], StringSplitOptions.RemoveEmptyEntries) |> Set.ofArray

/// Words that any of these questions may have.
let private plain =
    words
        "dm gm ok so and please tell us me show list remind say again now currently right today still yet far
i we our my the a an of all any every is are was were am be been do does did have has had got what what's whats which who who's whom"

/// Every word is one of these, once the names are taken out.
let private isOnly (known: Set<string>) (names: string list) (text: string) =
    let without =
        (text.ToLowerInvariant(), names |> List.sortByDescending _.Length)
        ||> List.fold (fun text name ->
            Regex.Replace(text, $@"(?<!\p{{L}}){Regex.Escape(name.ToLowerInvariant())}(?:'s|')?(?!\p{{L}})", " "))

    wordsOf without |> List.forall (fun word -> plain.Contains word || known.Contains word)

let private hasAny (known: Set<string>) (text: string) = wordsOf text |> List.exists known.Contains

/// A name, and each word of it that may stand for it.
let private namesOf (name: string) = name :: Cues.namingWords name

let private isNamed (text: string) (name: string) =
    namesOf name
    |> List.exists (fun word -> Cues.hasWord (word.ToLowerInvariant()) (text.ToLowerInvariant()))

// ---------- Jobs ----------

let private jobWords = words "job jobs quest quests errand errands task tasks"
let private payWords = words "pay pays paid reward rewards owe owes owed promise promised"

let private aroundJobs =
    jobWords
    + payWords
    + words
        "left open active taken on there done finished finish over complete completed ended failed remaining to many how much for from by
offer offered offers agree agreed will would get gold money"

/// What the asker has paid for the job since it was taken, and what they still owe.
let private paidFor (pages: Page list) (hook: Hook) (asker: Character) (taken: int) =
    let since =
        pages
        |> List.mapFold
            (fun world page ->
                let step world event =
                    let paid =
                        match event with
                        | PromisePaid(id, gold) -> Some(id, gold)
                        | PromiseKept id ->
                            world.Promises
                            |> List.tryFind (fun promise -> promise.Id = id && promise.Open)
                            |> Option.map (fun promise -> id, promise.Amount)
                        | _ -> None

                    paid, Evolve.evolve world event

                let paid, after = List.mapFold step world (Evolve.pageEvents page)

                let made =
                    Evolve.pageEvents page
                    |> List.choose (function
                        | PromiseMade promise -> Some promise
                        | _ -> None)

                (page.Number, List.choose id paid, made), after)
            Evolve.empty
        |> fst
        |> List.filter (fun (number, _, _) -> number >= taken)

    let theirs =
        since
        |> List.collect (fun (_, _, made) -> made)
        |> List.filter (fun promise ->
            promise.From = asker.Id
            && promise.Item.IsNone
            // Their other debts are not this job's: its pay goes by its id or its title.
            && (JobPayment.isPayOf asker.Id hook promise.Id || promise.For.Contains hook.Title))
        |> List.map _.Id
        |> Set.ofList

    let paid =
        since
        |> List.collect (fun (_, paid, _) -> paid)
        |> List.filter (fst >> theirs.Contains)
        |> List.sumBy snd

    let owed =
        Promises.opened (Evolve.ofPages pages)
        |> List.filter (fun promise -> theirs.Contains promise.Id)
        |> List.sumBy _.Amount

    paid, owed

/// `isKnown`: the players have this person's name.
let private jobsOf (isKnown: CharacterId -> bool) (pages: Page list) : Job list =
    let world = Evolve.ofPages pages
    let known (person: Character) = if isKnown person.Id then Some person else None

    let taken (quest: Quest) =
        world.Hooks
        |> List.tryPick (fun hook ->
            match hook.Taken, hook.Holder with
            | Some(id, page), ContactPerson who when id = quest.Id ->
                World.tryCharacter who world |> Option.map (fun asker -> hook, page, asker)
            | _ -> None)

    let quests =
        [ for quest in world.Quests.Values do
              let hook = taken quest
              let paid = hook |> Option.map (fun (hook, page, asker) -> asker, paidFor pages hook asker page)

              let settled =
                  match paid with
                  | Some(asker, (paid, owed)) when paid > 0 || owed > 0 ->
                      match known asker with
                      | Some asker ->
                          [ if paid > 0 then
                                $"paid {Gold.words paid}"
                            if owed > 0 then
                                $"still owes {Gold.words owed}" ]
                          |> String.concat " and "
                          |> fun deeds -> $"{asker.Name} {deeds}."
                      | None ->
                          [ if paid > 0 then
                                $"were paid {Gold.words paid}"
                            if owed > 0 then
                                $"are still owed {Gold.words owed}" ]
                          |> String.concat " and "
                          |> fun deeds -> $"You {deeds}."
                  | _ -> ""

              { Title = quest.Title
                Asker = hook |> Option.bind (fun (_, _, asker) -> known asker)
                Goal = quest.Goal
                State =
                  match quest.Status with
                  | Active -> Open
                  | Completed _ -> Done
                  | QuestStatus.Failed _ -> Failed
                Pay =
                  match quest.Status, hook with
                  | Active, Some(hook, page, _) when hook.Place.IsSome ->
                      let atTaking = Evolve.ofPages (pages |> List.filter (fun told -> told.Number <= page))
                      $"{SideQuests.payWords atTaking hook.Pay} {settled}".Trim()
                  | _ -> settled } ]

    let offered =
        JobOffer.heard pages
        |> List.map (fun job ->
            { Title = ""
              Asker = World.tryCharacter job.Who world |> Option.bind known
              Goal = job.Goal
              Pay = job.Pay
              State = Offered })

    quests @ offered

let private sentence (text: string) = text.Trim().TrimEnd('.') + "."

let private jobText (job: Job) =
    let asker = job.Asker |> Option.map _.Name

    match job.State with
    | Open ->
        let from = asker |> Option.map (fun name -> $" for {name}") |> Option.defaultValue ""
        $"\"{job.Title}\"{from} is still open: {sentence job.Goal} {job.Pay}"
    | Done -> $"\"{job.Title}\" is done. {job.Pay}"
    | Failed -> $"\"{job.Title}\" failed. {job.Pay}"
    | Offered ->
        let from =
            asker |> Option.map (fun name -> $"{name} offers a job") |> Option.defaultValue "A job is offered"

        $"{from} that you have not taken: {sentence job.Goal} {job.Pay}"
    |> _.Trim()

/// The party's own debt or promise, or what somebody does for a living: no job of the party's.
let private isOther (part: string) =
    [ @"(?<!\b(?:are|were|get) )\b(?:we|i) (?:still |already |ever )?(?:owed?|promised?|pay|paid)\b"
      @"\bjobs? (?:do|does|did|has|have|had|is|was) (?!we\b|i\b|the party\b)" ]
    |> List.exists (fun pattern -> Regex.IsMatch(part, pattern, RegexOptions.IgnoreCase))

/// Of the jobs in general, or of those that the part names by their asker or title.
let private askedOfJobs (isKnown: CharacterId -> bool) (pages: Page list) (part: string) : string option =
    // Most questions speak of neither: the pages are not folded for them.
    if isOther part || not (hasAny (jobWords + payWords) part) then
        None
    else
        let jobs = jobsOf isKnown pages

        let titleWords (job: Job) =
            wordsOf job.Title
            |> List.filter (fun word -> word.Length > 3 && not (Pacing.stopWords.Contains word))

        let isMeant (job: Job) =
            job.Asker |> Option.exists (fun asker -> isNamed part asker.Name)
            || titleWords job |> List.exists (fun word -> Cues.hasWord word (part.ToLowerInvariant()))

        let names =
            jobs
            |> List.collect (fun job ->
                titleWords job @ (job.Asker |> Option.map (_.Name >> namesOf) |> Option.defaultValue []))

        let isOfJobs = isOnly aroundJobs names part

        match jobs |> List.filter isMeant with
        | _ when not isOfJobs -> None
        | _ :: _ as meant -> meant |> List.map jobText |> String.concat " " |> Some
        // "How much will it pay?" may be about anything.
        | [] when not (hasAny jobWords part) -> None
        | [] when jobs.IsEmpty -> Some "You have no job yet, and nobody has offered you one."
        | [] ->
            let order =
                function
                | Open -> 0
                | Offered -> 1
                | Done
                | Failed -> 2

            let isOpen = jobs |> List.exists _.State.IsOpen

            [ if not isOpen then
                  "You have no job open."
              yield! jobs |> List.sortBy (_.State >> order) |> List.map jobText ]
            |> String.concat " "
            |> Some

// ---------- People ----------

let private meetWords = words "met meet"

let private aroundMeeting =
    meetWords + words "with everyone everybody people person names until along way here"

let private aroundPlaces = words "where where's last see seen saw meet met find"

let private metText (met: Met list) =
    let living, dead = met |> List.partition (_.IsDead >> not)
    let here, elsewhere = living |> List.partition _.IsHere
    let names (people: Met list) = people |> List.map _.Name |> Names.joinAnd

    [ if not here.IsEmpty then
          $"Here with you: {names here}."
      if not elsewhere.IsEmpty then
          let places =
              elsewhere
              |> List.groupBy _.Place
              |> List.map (fun (place, people) -> $"{names people} at {place}")
              |> String.concat "; "

          $"Last seen elsewhere: {places}."
      if not dead.IsEmpty then
          $"Dead: {names dead}." ]
    |> String.concat " "

let private whereText (person: Met) =
    if person.IsDead then $"{person.Name} is dead. You last saw them at {person.Place}."
    elif person.IsHere then $"{person.Name} is here with you, at {person.Place}."
    else $"You last saw {person.Name} at {person.Place}."

let private askedOfPeople (met: Met list) (part: string) : string option =
    let isWhere = Regex.IsMatch(part, @"^(?:\w+,? )?where\b", RegexOptions.IgnoreCase)

    let isWho =
        Regex.IsMatch(part, @"\b(?:who|whom|everyone|everybody|people|person)\b", RegexOptions.IgnoreCase)

    if
        isWho
        && hasAny meetWords part
        && isOnly aroundMeeting [] part
        && not (Cues.hasWord "here" (part.ToLowerInvariant()))
    then
        Some(if met.IsEmpty then "You have met nobody yet." else metText met)
    elif isWhere then
        match met |> List.filter (fun person -> isNamed part person.Name) with
        // Two of a name: the DM may know which is meant.
        | [ person ] when isOnly aroundPlaces (namesOf person.Name) part -> Some(whereText person)
        | _ -> None
    else
        None

// ---------- Skills ----------

let private aroundSkills =
    words
        "skill skills skilled good best better bonus modifier trained proficient proficiency at in with how for heal healing's"

let private signed (value: int) = if value < 0 then $"{value}" else $"+{value}"

/// How good a hero is at healing: the skill, and the healing spells they have ready.
let healing (hero: Character) =
    let skill = if hero.SkillProficiencies.Contains Medicine then "trained" else "not trained"

    let spells =
        hero.Spells
        |> Option.defaultValue Set.empty
        |> Set.toList
        |> List.choose Spells.tryFind
        |> List.filter _.Effect.IsHealing
        |> List.map _.Name

    let cast = if spells.IsEmpty then "" else $" They can cast {Names.joinAnd spells}."
    $"{hero.Name} has Medicine {signed (Sheet.skillBonus hero Medicine)} ({skill}).{cast}"

let private askedOfSkills (party: Character list) (speaker: Character option) (part: string) : string option =
    let text = part.ToLowerInvariant()

    let named =
        Srd.allSkills
        |> List.filter (fun skill -> Cues.hasWord ((Commands.skillName skill).ToLowerInvariant()) text)

    let asked =
        match named with
        | [] when Regex.IsMatch(text, @"\bheal(?:ing)?\b") -> [ Medicine ]
        | named -> named

    let known = aroundSkills + words "healing"
    let names = (party |> List.collect (_.Name >> namesOf)) @ (Srd.allSkills |> List.map Commands.skillName)

    // "Is Mira good?" and "do we have Medicine?" are no question about a skill for sure.
    let isOfSkills =
        hasAny (words "skill skills skilled good best better bonus modifier trained proficient proficiency") part

    if
        not isOfSkills
        || not (isOnly known names part)
        || (asked.IsEmpty && not (hasAny (words "skill skills") part))
    then
        None
    else
        let heroes =
            match party |> List.filter (fun hero -> isNamed part hero.Name), speaker with
            | [], Some speaker when hasAny (words "i my am") part -> [ speaker ]
            | [], _ -> party
            | meant, _ -> meant

        let isTrained (hero: Character) (skill: Skill) = hero.SkillProficiencies.Contains skill
        let bonus hero skill = $"{Commands.skillName skill} {signed (Sheet.skillBonus hero skill)}"

        match asked with
        | [] ->
            [ for hero in heroes do
                  match Srd.allSkills |> List.filter (isTrained hero) with
                  | [] -> $"{hero.Name} is trained in no skill."
                  | trained -> $"{hero.Name} is trained in {trained |> List.map (bonus hero) |> Names.joinAnd}." ]
        | _ when named.IsEmpty ->
            heroes |> List.sortByDescending (fun hero -> Sheet.skillBonus hero Medicine) |> List.map healing
        | asked ->
            [ for skill in asked do
                  for hero in heroes |> List.sortByDescending (fun hero -> Sheet.skillBonus hero skill) do
                      let trained = if isTrained hero skill then "trained" else "not trained"
                      $"{hero.Name} has {bonus hero skill} ({trained})." ]
        |> String.concat " "
        |> Some

// ---------- The whole question ----------

/// The part with "he" or "she" put as the one hero whom the parts before it name: "how many slots has Una, and is she good at
/// healing?"
let private withName (party: Character list) (before: string list) (part: string) =
    match party |> List.filter (fun hero -> before |> List.exists (fun earlier -> isNamed earlier hero.Name)) with
    | [ hero ] when hero.Pronouns.IsSome && not (party |> List.exists (fun hero -> isNamed part hero.Name)) ->
        let subject = hero.Pronouns |> Option.map Pronouns.subject |> Option.defaultValue ""
        Regex.Replace(part, $@"\b{subject}\b", hero.Name, RegexOptions.IgnoreCase)
    // "Which spells are lasting on us, and who is holding them?"
    | _ when
        before
        |> List.tryLast
        |> Option.exists (fun last -> Regex.IsMatch(last, @"\bspells\b", RegexOptions.IgnoreCase))
        ->
        Regex.Replace(part, @"(?<=\b(?:hold|holds|holding|held)\s)them\b", "the spells", RegexOptions.IgnoreCase)
    | _ -> part

/// The part speaks of somebody or something by "she" or "it", so it needs the parts before it to be read.
let private leansBack (part: string) =
    Regex.IsMatch(part, @"\b(?:he|she|they|him|her|them|it|his|their|its)\b", RegexOptions.IgnoreCase)
    // "And how many does the wolf have?"
    || Regex.IsMatch(
        part,
        @"^(?:(?:how many|how much|which) (?:does|do|did|has|have|is|are|will|can)|(?:what|how) about)\b",
        RegexOptions.IgnoreCase
    )

/// "Where are we?", and nothing else.
let private asksWhere (part: string) =
    Regex.IsMatch(
        part,
        @"^(?:(?:hey|ok|okay|and|so|dm|gm|please)\b[\s,]*)*where\s+(?:(?:exactly|now)\s+)?(?:are|is)\s+(?:we|the party)(?:\s+(?:all|both|now|right now|exactly|currently|standing|at the moment|again))*$",
        RegexOptions.IgnoreCase
    )

/// The players have this person's name: the page lists them by it (and not by their look, `Strangers`), or they are of the party.
let isKnown (world: World) (met: Met list) (id: CharacterId) =
    let isTheirs (name: string) =
        World.tryCharacter id world
        |> Option.exists (fun person -> String.Equals(person.Name, name, StringComparison.OrdinalIgnoreCase))

    List.contains id world.Party
    || met |> List.exists (fun person -> person.Id = id && isTheirs person.Name)

/// What code can say of the question. `met`: whom the party has met, companions apart.
let answer (pages: Page list) (met: Met list) (question: string) : Answered =
    let world = Evolve.ofPages pages
    let speaker = Commands.defaultActor world
    let party = world.Party |> List.choose world.Characters.TryFind
    let question = question.Trim()

    let known (part: string) =
        let part = Text.straighten part

        (if asksWhere part then Some(AlreadyThere.whereText pages world) else None)
        |> Option.orElseWith (fun () -> askedOfJobs (isKnown world met) pages part)
        |> Option.orElseWith (fun () -> askedOfPeople met part)
        |> Option.orElseWith (fun () -> askedOfSkills party (speaker |> Option.bind world.Characters.TryFind) part)
        |> Option.orElseWith (fun () -> Ask.answer world speaker part)

    let answers =
        partsOf question
        |> List.fold (fun parts part -> parts @ [ withName party parts part ]) []
        |> List.map (fun part -> part, known part)

    /// Read alone, the DM could not tell what is asked: it speaks of an answered part, or is a scrap of one question ("which
    /// spells do we know and can cast").
    let isTorn =
        answers
        |> List.skipWhile (snd >> Option.isNone)
        |> List.exists (fun (part, answer) -> answer.IsNone && leansBack part)
        || answers |> List.exists (fun (part, answer) -> answer.IsNone && (wordsOf part).Length < 3)

    match answers |> List.filter (snd >> Option.isNone) |> List.map fst with
    | rest when isTorn || rest.Length = answers.Length ->
        // As one question, as before.
        match Ask.answer world speaker question with
        | Some whole ->
            { Parts = [ question, whole ]
              Rest = None }
        | None -> { Parts = []; Rest = Some question }
    | rest ->
        { Parts =
            answers
            |> List.choose (fun (part, answer) -> answer |> Option.map (fun answer -> part, answer))
            |> List.distinctBy snd
          Rest = if rest.IsEmpty then None else Some(rest |> List.map (fun part -> $"{part}?") |> String.concat " ") }
