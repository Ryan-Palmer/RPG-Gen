/// The story arc (#211, docs/design/story-arc.md): the arc writer, the reviser, the beat and safe-place questions, and
/// the lines the arc adds to the Resolver's note and the plotter's request. New prompts, unmeasured until the step 1
/// spike and the step 4 A/B. Lines are joined with "\n" in code. No example phrasings (docs/holly-lessons.md).
module RPGGen.Engine.ArcPrompts

open System
open RPGGen.Core

/// The arc writer: the DM drafting the story's shape before play and at act breaks. It writes words only; code gives
/// every key and checks every link and count (StoryArc.ofSpine, ofDetail, withRoutes) and decides when it is asked.
let arcWriter =
    [ "You are the dungeon master of an illustrated D&D storybook, planning the story's shape in secret. The players never read what you write here. Write only what you are asked for under WRITE NOW."
      ""
      "Prepare situations, not plots: places, people, and what the opponents want and will do. Never decide what the party does, where they go or how they win."
      ""
      "- A beat is one concrete thing that happens or is learned, small enough to happen on one page, in one place, with the people it names. It is a situation the party can arrive at, never a deed of the party."
      "- A lead is what the party learns that points them to a beat: one sentence."
      "- A route is one clue to a beat: what the party could see, hear, find or be told, and where. It points toward the beat and never states it."
      "- A front is someone who wants something and the steps they take if nobody stops them; the last step is the outcome the party would want to prevent."
      "- The cast is the people, creatures, places and things the beats need, each with an exact name and one line saying who or what they are to the story. A party member is never in the cast."
      "- Each cast entry is one kind, by what it is and never by what it is called. Person: anyone of the world's peoples, human or not, and any band, crew or gang of them, also when they are named after a beast or a spirit. Creature: a being that is not of the world's peoples: an animal, a monster, an undead, a spirit, an object that moves by itself, a force of nature with a will. Place: somewhere to go. Thing: an object that does not act."
      ""
      "Use the cast's exact names wherever you name them. Keep to the world's tone and limits. Build on what has already happened and never contradict it." ]
    |> String.concat "\n"

let private partyLines (world: World) =
    world.Party
    |> List.choose (fun id -> World.tryCharacter id world)
    |> List.map (fun character -> $"- {character.Name}: {character.Concept}")

/// What the player asked for in the quest builder (#222), at the end of the spine's request. Its people and places are
/// put in the cast by code (StoryArc.ofSpine). Nothing with no brief, so the request is then as before.
let private askedFor (world: World) =
    match world.Brief with
    | None -> []
    | Some brief ->
        [ yield ""
          yield "WHAT THE PLAYERS ASKED FOR (build the story on it):"
          yield $"- The idea: {brief.Premise}"
          yield
              $"- The main quest: {brief.MainQuest} The Throughline keeps this quest, and the Ending asks whether it is done."
          yield
              "- Already in the cast, so do not list them under Cast again. Give each a part in the story, and use these exact names in Present, Owner and Needs:"
          yield!
              brief.People
              |> List.map (fun person -> $"  - {person.Name} (person){Slice.bracket person.Pronouns}: {person.Nature}")
          yield!
              brief.Places
              |> List.map (fun place ->
                  let safety = if place.Safe then "a safe place" else "a dangerous place"
                  $"  - {place.Name} ({safety}): {place.About}") ]

/// What the arc writer knows before it writes: the world as it is, with the story so far. `about` stands in its place in
/// the calls before a sequel's opening page (`sequelAbout`).
let private known (about: string option) (world: World) (pages: Page list) =
    about |> Option.defaultWith (fun () -> (Slice.stateSlice world pages).TrimEnd())

/// `known`, then the party's lines, which `about` holds already.
let private knownWithParty (about: string option) (world: World) (pages: Page list) =
    [ yield known about world pages
      if about.IsNone then
          yield ""
          yield "THE PARTY (never in the cast):"
          yield! partyLines world ]

/// Call 1, the spine, before the opening page (or after the first turn page of a story with no arc): the story
/// starts at `start`, in the world as it is. `pages`: the story so far (only the opening page, or none).
let spineUser (about: string option) (world: World) (pages: Page list) (start: Location) =
    // A sequel's heroes may have done what they set out to do (#223).
    let tie = if about.IsNone then " Tie at least one act to a party member's concept." else ""

    String.concat
        "\n"
        [ yield! knownWithParty about world pages
          yield ""
          yield "WRITE NOW: the whole story's shape, in three acts."
          yield "- Throughline: one sentence saying what the story is about."
          yield "- Ending: one yes-or-no question that the whole story answers."
          yield
              "- Cast: the people, creatures, places and things the opening and the three acts need. Name: an exact name. Role: one line. Kind: Person, Creature, Place or Thing. Wants: a person's or creature's aim in one sentence, else empty. Safety: Safe for a place where the party can rest, talk and trade without danger (a town, an inn, a camp), else Dangerous. Hub: Hub for a place where strangers come and go and could hear of paid work (a village, an inn, a market), else NotHub. Pronouns: a person's or creature's, She, He, They or It (They for a band; It for an animal or a thing); It for a place or a thing."
          yield
              $"- Opening: the story starts at {start.Name}. Situation: one or two sentences saying what is already happening there as the book opens, in front of the party: someone in trouble, a threat arriving, a quarrel, a theft or a discovery under way. Weather, scenery and quiet study are not a situation. Present: the cast names of the people and creatures there."
          yield
              "- Acts: three, each building on the one before. Question: what the act is about, as a question. Front: Name (a few words), Owner (a person's or creature's cast name, or nobody for a danger that is no one's plan), Wants (one sentence), Steps (three to five, one sentence each, the outcome last), Pace (Fast, Steady or Slow). TurningPoint: What (the act's key event, one page-sized sentence: one thing that happens in one place, never what the party does, decides or chooses), Lead (what points the party there), Needs (the cast names it needs)."
          yield
              $"The last act's turning point is the event that settles the ending question: something that happens, which the party can be there for; never a choice or deed of the party.{tie} Every name in Present, Owner and Needs is the exact name of an entry in your Cast: put anyone and anything you name there in the Cast."
          yield! askedFor world ]

// ---------- A sequel's opening (#223, docs/design/sequel-books.md §9) ----------
// The arc writer is told what the world is like, who the party are and what code picked, and nothing of the earlier book.

/// Not the world's rule of magic: a first book is often about it ("the dead may walk where the runes are broken"), and told
/// of it the plan was that story again. The storyteller and every later step know it.
let private worldLine (bible: WorldBible) =
    let parts =
        [ "Tone", bible.Tone; "Never", bible.Limits ]
        |> List.filter (fun (_, words) -> not (String.IsNullOrWhiteSpace words))
        |> List.map (fun (label, words) -> $" {label}: {words}.")

    $"THE WORLD: {bible.Genre}.{String.concat String.Empty parts}"

/// What the arc writer knows before it plans a sequel that starts where `world` has the party.
let sequelAbout (picks: Sequel.Picks) (world: World) =
    let start = world.Locations[world.PartyLocation]

    let hero (character: Character) =
        let kind = character.Class |> Option.map string |> Option.defaultValue "adventurer"
        $"- {character.Name}{Slice.bracket character.Pronouns}: {kind}. {character.Visual}"

    String.concat
        "\n"
        [ yield worldLine world.Bible
          yield ""
          yield "THE PARTY (never in the cast):"
          yield! world.Party |> List.map (fun id -> hero world.Characters[id])
          yield ""
          yield "THIS STORY, already settled:"
          yield $"- It starts at {start.Name}, where the party has never been. {start.Description}"
          yield $"- The threat is {picks.Threat}."
          yield $"- What is at stake is {picks.Stake}."
          yield "- The first act's front belongs to someone the party has never met."
          match picks.Thread with
          | Some(Sequel.Person(id, known)) ->
              yield
                  $"- One person from the party's past is there as the book opens, and has a small part: {world.Characters[id].Name}{Slice.bracket world.Characters[id].Pronouns}, {known}. Everyone else is new."
          | Some(Sequel.Errand quest) ->
              yield
                  $"- One matter from the party's past comes back in a small part: an open quest, {quest.Title}: {quest.Goal} Everyone in the story is new."
          | None -> yield "- Everyone in it is new." ]

/// The places a sequel may start at; code picks one of them (Sequel.choosePlace).
let newPlacesUser (world: World) =
    String.concat
        "\n"
        [ worldLine world.Bible
          ""
          "WRITE NOW: six places in this world where a new story could begin, each unlike the others, about a week's travel from everything the party knows. Name: a name of its own, as people there would say it. Description: one or two sentences on what the place is and who lives or passes there; nothing that is going wrong there. Visual: what an illustrator would draw." ]

/// Whether a kind of threat is at the heart of the finished book, so that its sequel has another.
let threatRule =
    "You help plan a D&D storybook game. Judge only the words given, strictly by the question."

let threatQuestion (finished: Arc) (threat: string) (order: string list) =
    let options =
        Map
            [ "YES", $"the story is about {threat}"
              "NO", "it is about something else, or this is only a small part of it" ]

    String.concat
        "\n"
        [ yield $"What the story is about: {finished.Throughline}"
          yield $"The question it answers: {finished.Ending}"
          yield! finished.Acts |> List.map (fun act -> $"Act {act.Number}: {act.Question}")
          yield $"Is {threat} at the heart of this story?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

let private castLines (arc: Arc) =
    arc.Cast
    |> List.map (fun entry ->
        let kind =
            match entry.Kind with
            | CastPerson -> "person"
            | CastCreature -> "creature"
            | CastPlace -> "place"
            | CastThing -> "thing"

        let pronouns =
            entry.Pronouns |> Option.map (fun known -> $", {Pronouns.written known}") |> Option.defaultValue ""

        let met = if entry.Bound.IsSome then ", met" else ""
        let wants = entry.Wants |> Option.map (fun wants -> $" Wants: {wants}") |> Option.defaultValue ""
        $"- {entry.Name} ({kind}{pronouns}{met}): {entry.Role}{wants}")

let private actLine (arc: Arc) (act: Act) =
    let turn =
        StoryArc.turnOf act.Number arc
        |> Option.map (fun beat -> $" Turning point: {beat.What}")
        |> Option.defaultValue ""

    let state =
        match act.Began, act.Ended with
        | _, Some page -> $" (ended on page {page})"
        | Some page, None -> $" (in play since page {page})"
        | None, None -> " (to come)"

    let wanting = if act.Front.Wants = "" then "" else $", wanting {act.Front.Wants}"
    $"- Act {act.Number}{state}: {act.Question} Front: {act.Front.Name}{wanting}.{turn}"

let private beatLine (beat: Beat) =
    let state =
        match beat.Reached, beat.Lost with
        | Some page, _ -> $" (happened on page {page})"
        | _, Some page -> $" (lost on page {page})"
        | None, None -> ""

    let turn = if beat.Turn then " [turning point]" else ""
    $"- [{StoryArc.beatKey beat.Key}] act {beat.Act}{turn}: {beat.What}{state}"

/// The arc so far, for the arc writer and the reviser.
let arcText (arc: Arc) =
    String.concat
        "\n"
        [ yield $"THROUGHLINE: {arc.Throughline}"
          yield $"ENDING QUESTION: {arc.Ending}"
          yield "ACTS:"
          yield! arc.Acts |> List.map (actLine arc)
          yield "BEATS:"
          yield! arc.Beats |> List.map beatLine
          yield "CAST:"
          yield! castLines arc ]

let private countWord (count: int) =
    match count with
    | 2 -> "two"
    | 3 -> "three"
    | 5 -> "five"
    | other -> string other

/// Call 2, one act's node beats, with the story so far and the arc's fixed parts in view.
let detailUser (about: string option) (world: World) (pages: Page list) (arc: Arc) (act: Act) =
    let turn = StoryArc.turnOf act.Number arc |> Option.map _.What |> Option.defaultValue "(none yet)"

    String.concat
        "\n"
        [ yield! knownWithParty about world pages
          yield ""
          yield "THE STORY'S SHAPE:"
          yield arcText arc
          yield ""
          yield $"WRITE NOW: act {act.Number} in detail. Its question: {act.Question} Its turning point: {turn}"
          yield
              $"- Beats: {countWord (StoryArc.nodesOf world)} node beats, different from each other, each a way toward the turning point that does not need the others. What: one page-sized sentence saying what happens or what is there, in one place; never what the party does, finds, discovers or decides. Lead: what points the party there. Needs: the cast names it needs (a person, a creature, a place, a thing)."
          yield
              "- Cast: only new people, creatures, places and things the beats need that the cast does not hold yet (Name, Role, Kind, Wants, Safety, Hub, Pronouns as before); an empty list if none." ]

/// Call 3, routes: three for each of these beats, each sited on a cast name or anywhere.
let routesUser (about: string option) (world: World) (pages: Page list) (arc: Arc) (beats: Beat list) =
    String.concat
        "\n"
        [ yield known about world pages
          yield ""
          yield "THE STORY'S SHAPE:"
          yield arcText arc
          yield ""
          yield "WRITE NOW: three routes for each of these beats:"
          yield! beats |> List.map (fun beat -> $"- [{StoryArc.beatKey beat.Key}] {beat.What} (lead: {beat.Lead})")
          yield
              "Each route: Text, one sentence saying what the party could see, hear, find or be told that points toward the beat without stating it; Via, the cast name where the clue is, or anywhere for a rumour, a letter or a sign that can reach the party wherever they are. Put the three routes of a beat in different places, at least one of them anywhere or where the party already is." ]

/// Who and what may hold a job here as the players know it: a person of the arc's whom no page has named is left out.
let jobHolders (seen: PlayersView.Seen) (world: World) : Contact list =
    SideQuests.holders world
    |> List.filter (fun holder ->
        match holder with
        | ContactPerson id -> PlayersView.showsCharacter seen id
        | ContactPlace _ -> true)

/// Jobs for the hub the party is in (#272, docs/design/side-quests-in-play.md section 5). Words only, until the party
/// takes one. A job's title and goal are shown to the players word for word, so the writer reads only what they know
/// (`PlayersView.seen`): nothing of the arc, and no role the arc gave someone.
let hooksUser (seen: PlayersView.Seen) (world: World) (pages: Page list) =
    let place = world.Locations[world.PartyLocation]

    let people =
        jobHolders seen world
        |> List.choose (fun holder ->
            match holder with
            | ContactPerson id -> World.tryCharacter id world
            | ContactPlace _ -> None)

    let about (person: Character) = if seen.ArcMade.Contains(Character person.Id) then person.Visual else person.Concept

    String.concat
        "\n"
        [ yield (Slice.playersSlice seen pages).TrimEnd()
          yield ""
          yield "THE PARTY (never the ones who offer a job):"
          yield! partyLines world
          if not world.Hooks.IsEmpty then
              yield ""
              yield "JOBS OFFERED ALREADY (write other ones):"
              yield! world.Hooks |> List.map (fun hook -> $"- {hook.Title}: {hook.Goal}")
          yield ""
          yield
              $"WRITE NOW: two or three jobs that a stranger could hear of at {place.Name}. Each is a small adventure of its own near here, about local people and their trouble. None is part of the story so far or of a quest above: a job never needs its people, things or questions, and could be done if that story did not exist. Make the jobs different kinds of trouble from each other."
          yield "- Title: the job's name, two to five words."
          yield
              "- Goal: one sentence saying what is asked and what counts as done. Name whoever or whatever it is about, by name and never by id. Never say how to do it."
          yield
              $"- Holder: who has the job. {Id.location place.Id} for one that is common talk or on a notice here; or the id of a person here for a trouble of their own, at most one job each."
          for person in people do
              yield $"  - {Id.character person.Id}: {person.Name}, {about person}"
          yield
              "- Pay: Unpaid (thanks or a favour), Small (an errand with little danger), Fair (some danger) or Rich (great danger, from someone who can pay it)." ]

let private shapeWords (shape: SideShape) =
    match shape with
    | Rescue -> "bring someone back from danger"
    | Hunt -> "track down a beast or an outlaw"
    | Mystery -> "find out what happened"
    | Heist -> "get something out of a guarded place"
    | Defence -> "hold a place or a person against an attack"
    | Escort -> "bring someone or something safely to a place"
    | Feud -> "settle a quarrel"
    | Race -> "get there or get it before a rival"
    | Fetch -> "find something and bring it back"

/// The small story of a job the party took (#272, docs/design/side-quests-in-play.md sections 2 and 5). The DM's own: no
/// player reads it before a page tells it. The main story is there only to be kept out of it.
let questUser (world: World) (pages: Page list) (hook: Hook) =
    let holder = SideQuests.holderName world hook

    // The main story often starts where a job is offered, and a job's clues may be there too.
    let here = world.Locations[world.PartyLocation].Name

    let mainStory =
        match world.Arc with
        | None -> []
        | Some arc ->
            let names =
                arc.Cast
                |> List.map _.Name
                |> List.filter (fun name -> not (StoryArc.sameName holder name || StoryArc.sameName here name))
                |> String.concat ", "

            [ ""
              "THE MAIN STORY (this job is not part of it):"
              arc.Throughline
              $"Its people, places and things, never used in this job: {names}" ]

    let shapes =
        SideQuests.shapes world
        |> List.map (fun shape -> $"{shape} ({shapeWords shape})")
        |> String.concat ", "

    String.concat
        "\n"
        [ yield (Slice.stateSlice world pages).TrimEnd()
          yield ""
          yield "THE PARTY (never in the cast):"
          yield! partyLines world
          yield! mainStory
          yield ""
          yield "THE JOB THE PARTY TOOK:"
          yield $"{hook.Title}: {hook.Goal}"
          yield $"Offered by: {holder}"
          yield ""
          yield
              "WRITE NOW: this job as a small story near here in three parts, then its reward. Doing the job gets done exactly what was asked, no less and nothing else."
          yield $"- Shape: the kind of job. One of: {shapes}."
          yield
              $"- Cast: two to five people, creatures, places and things that the parts need: new ones, or from HERE by their exact names. {holder} is in the cast already, so do not list that name. Name: an exact name. Role: one line. Kind: Person, Creature, Place or Thing. Wants: a person's or creature's aim in one sentence, else empty. Safety: Safe or Dangerous. Hub: NotHub, unless it is a place where strangers could hear of paid work. Pronouns: a person's or creature's, She, He, They or It (They for a band; It for an animal or a thing); It for a place or a thing. Include at least one new place."
          yield
              "- Who: the cast name of the person or creature the job matters to most. Loses: what they lose if it fails."
          yield
              "- Obstacle: what stands in the way. Setback: a new trouble that comes on top of it: something that happens, or someone or something that is there. Climax: the scene just before the job is decided, with the one or the thing that it is about in it, and never how it ends."
          yield
              "  For each of the three. What: one page-sized sentence of at most 25 words saying what happens or what is there, in one place; never what the party does, finds, discovers or decides. Lead: what points the party there. Needs: the cast names that What names."
          yield
              "  Routes: three clues that point the party toward the part without stating it. Text: one sentence saying what the party could see, hear, find or be told. Via: the cast name where the clue is, or anywhere for a rumour, a letter or a sign that can reach the party wherever they are. Put the three in different places, at least one of them anywhere or where the party already is."
          yield
              $"- HandIn: {holder} if the party goes back there to be thanked or paid, or {StoryArc.nobody} if the job ends where it is decided."
          yield
              "- Reward: What, one sentence saying what happens when the job is done, without a sum of money; Needs, the cast names it needs."
          yield
              "Every name in Who, Needs and Via is the exact name of an entry in your Cast, or the one who offered the job." ]

let private causeText (cause: Revision) (arc: Arc) =
    match cause with
    | BeatLost key ->
        let what = StoryArc.tryBeat key arc |> Option.map _.What |> Option.defaultValue (StoryArc.beatKey key)

        $"A beat can no longer happen as written, because someone or something it needs is dead or destroyed: [{StoryArc.beatKey key}] {what}. Let the story reach its point another way: give the beat to someone else (Recasts), reword it, or, if it was the turning point, make a node beat of its act the turning point (Turns)."
    | FrontStopped number ->
        $"The owner of act {number}'s front is dead. Someone may take the plan on (Owners), or the act goes on without a front."
    | FrontFilled number ->
        $"Act {number}'s front has reached its outcome. Reword the act's turning point so that it fits the situation the outcome made (Rewords)."
    | Drift pages ->
        $"The party has gone {pages} pages without coming nearer the story. Add a route to the beat the story leans toward, sited on someone or something with the party now (Routes)."
    | ActBreak number ->
        $"Act {number} has just ended. Adjust the acts to come to fit what happened: reword their beats, move or add beats, change who owns a front, and if the story has truly changed course, reword the throughline and the ending question."

/// The reviser's request (§8): the trigger, the arc's future, what is already true, the story so far.
let reviseUser (world: World) (pages: Page list) (arc: Arc) (cause: Revision) =
    let fixedLines =
        [ yield! arc.Beats |> List.filter _.Reached.IsSome |> List.map (fun beat -> $"- {beat.What}")
          yield!
              arc.Cast
              |> List.filter _.Bound.IsSome
              |> List.map (fun entry -> $"- {entry.Name} [{StoryArc.castKey entry.Key}] has been met: {entry.Role}")
          yield!
              world.Notebook.Secrets
              |> List.filter Notebook.earned
              |> List.map (fun secret -> $"- {secret.Truth}") ]

    let keyed = arc.Cast |> List.map (fun entry -> $"- [{StoryArc.castKey entry.Key}] {entry.Name}")

    String.concat
        "\n"
        [ yield (Slice.stateSlice world pages).TrimEnd()
          yield ""
          yield "THE STORY'S SHAPE:"
          yield arcText arc
          yield "CAST KEYS:"
          yield! keyed
          yield ""
          yield "ALREADY TRUE (never contradict it):"
          yield! (if fixedLines.IsEmpty then [ "- nothing yet" ] else fixedLines)
          yield ""
          yield $"WHY: {causeText cause arc}"
          yield
              "WRITE NOW: as few edits as will do, often one; leave every other list empty. Refer to beats and cast by their keys, and to people, places and things in the world by their ids." ]

// ---------- The draft's checks (#211 step 1, Ryan 17 Dec: "Add beat checks") ----------
// Three narrow yes/no questions on what the arc writer drafted; a part that fails is redrafted once with the failed
// question named (ArcStep). Read from odds in both option orders, as the other side questions.

let private yesNo (fact: string) (question: string) (yes: string) (no: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no ]

    String.concat
        "\n"
        [ yield fact
          yield question
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

let checkRule =
    "You help plan a D&D storybook game. Judge only the words given, strictly by the question."

/// A beat is one thing that happens in one place, small enough for one page.
let onePlaceQuestion (what: string) =
    yesNo
        $"Planned event: {what}"
        "Is this one thing that happens in one place, small enough to show on one page?"
        "one thing, in one place"
        "several things, or spread over several places"

/// A beat is a situation in the world, not something the party does, finds or decides.
let situationQuestion (what: string) =
    yesNo
        $"Planned event: {what}"
        "Is this a situation in the world, rather than something the party does, finds, discovers or decides?"
        "a situation in the world"
        "something the party does, finds, discovers or decides"

/// The opening's situation is already under way in front of the party.
let underWayQuestion (situation: string) =
    yesNo
        $"Opening situation: {situation}"
        "Is something already under way here, in front of the party, more than weather, scenery or quiet study?"
        "something is already happening"
        "only weather, scenery or quiet study"

/// The words the redraft is told for each failed check.
let onePlaceFailed =
    "it is not one thing in one place: make it one event, in one place, small enough for one page"

let situationFailed =
    "it says what the party does, finds, discovers or decides: write what happens in the world, or what is there"

let underWayFailed =
    "nothing is already under way: write something happening in front of the party (someone in trouble, a threat arriving, a quarrel, a theft)"

// ---------- Side questions ----------

/// The beat question (§7): did the page show the beat happening? Asked only about the beat whose "next turn" line
/// was in the page's note. YES in both orders at the threshold (StoryArc.beatThreshold).
/// Step 3 wording round (18 Dec, tune half only): the first wording accepted pages that showed part of the event or
/// something like it (a crate but not what was in it, the right thing in the wrong place).
let beatRule =
    "You help run a D&D storybook game. An event has happened only when the story plainly shows all of it happening as written: the same thing, in the same place. Part of it, something like it, a sign of it, plans, hints or talk about it are not enough."

let beatQuestion (beat: Beat) (input: string) (told: string) (order: string list) =
    let options =
        Map
            [ "YES", "what happened plainly shows all of this event, as written"
              "NO", "only part of it, something like it, or not yet" ]

    String.concat
        "\n"
        [ yield $"Event: {beat.What}"
          yield $"The player wrote: {input}"
          yield $"What happened: {told}"
          yield "Did this page show this event happening?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

/// The taken question (#272), after a page with jobs in its note: did the party agree to this one?
let takenRule =
    "You help run a D&D storybook game. A party has taken a job when it plainly agrees to do it, or begins to do it, even with a joke or a grumble. Interest in it, questions about it, bargaining over it, a promise to think about it and a refusal are not enough. Taking another job is not taking this one, and a job that is withdrawn or already over by the end of the page is not taken, whatever the party said."

let takenQuestion (title: string) (goal: string) (holder: string) (input: string) (told: string) (order: string list) =
    let options =
        Map
            [ "YES", "the party agreed to do this very job, or began to do it"
              "NO", "they did not, or not yet, or it was another job, or the job is no longer there to do" ]

    String.concat
        "\n"
        [ yield $"Job on offer: {title}. {goal}"
          yield $"Who has it: {holder}"
          yield $"The player wrote: {input}"
          yield $"What happened: {told}"
          yield "Did the party take this job on this page?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

/// The words that answer the choosing question for `count` jobs: a letter each, in the note's order, and none.
let chosenWords (count: int) = List.init count (fun index -> string (char (int 'A' + index))) @ [ "NONE" ]

/// The choosing question (#272), after a page with several jobs in its note: which one did the party take? `jobs`: title,
/// goal and holder, in the note's order. `read`: the page the player had read when they wrote, for "the first" or "the
/// other one".
let chosenQuestion
    (jobs: (string * string * string) list)
    (read: string)
    (input: string)
    (told: string)
    (order: string list)
    =
    let lettered = List.zip (List.truncate jobs.Length (chosenWords jobs.Length)) jobs

    let options =
        Map
            [ yield!
                  lettered
                  |> List.map (fun (letter, (title, _, _)) ->
                      letter, $"the party agreed to do \"{title}\", or began to do it")
              yield "NONE", "it took none of them, or not yet, or the job it wanted is no longer there to do" ]

    String.concat
        "\n"
        [ yield "Jobs on offer:"
          for letter, (title, goal, holder) in lettered do
              yield $"{letter}. {title} ({holder}): {goal}"
          yield $"What the player had just read: {read}"
          yield $"The player wrote: {input}"
          yield $"What happened: {told}"
          yield
              "Which of these jobs did the party take on this page? \"The first\" or \"the last\" means the order in what the player had just read. If the party wants more than one, answer the one it begins with, or else the one the player names first."
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

/// The served question (#334), after a page while a job is open and the place does not say whose page it was.
let servedRule =
    "You help run a D&D storybook game. The party has several stories open and may follow any of them, or none, for as long as it likes. Judge by what the player wrote: what the party sets out to do, goes toward, asks about or works at. Rest, meals, shopping and idle talk follow none of them."

/// `stories`: each one's name and what it is about, never a truth the party has not learned. `words`: `chosenWords`.
let servedQuestion (stories: (string * string) list) (input: string) (told: string) (order: string list) =
    let lettered = List.zip (List.truncate stories.Length (chosenWords stories.Length)) stories

    let options =
        Map
            [ yield! lettered |> List.map (fun (letter, (name, _)) -> letter, $"the party follows {name}")
              yield "NONE", "it follows none of them on this page, or it is not clear which" ]

    String.concat
        "\n"
        [ yield "Open stories:"
          for letter, (name, about) in lettered do
              yield $"{letter}. {name}: {about}"
          yield $"The player wrote: {input}"
          yield $"What happened: {told}"
          yield "Which of these stories is the party following on this page?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

/// The safe-place question (§7), once for each new place.
let safeRule =
    "You help run a D&D storybook game. A place is safe only when people can stop there without danger: rest, talk and trade. A place with enemies, wild beasts, traps or a threat close by is not safe."

let safeQuestion (place: Location) (order: string list) =
    let options =
        Map
            [ "YES", "a safe place to stop, such as a town, an inn or a camp"
              "NO", "not a safe place to stop" ]

    String.concat
        "\n"
        [ yield $"Place: {place.Name}. {place.Description}"
          yield
              "Is this a safe place to stop, where the party can rest, talk and trade without danger, such as a town, an inn or a camp?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

/// The hub question (#272), once for each new place, beside the safe-place question.
let hubRule =
    "You help run a D&D storybook game. A hub is a place where strangers come and go and someone could offer them work: people live, trade or gather there, and they talk to newcomers. A place that is empty, private, or closed or hostile to strangers is not a hub."

let hubQuestion (name: string) (description: string) (order: string list) =
    let options =
        Map [ "YES", "a place where strangers come and go and could hear of work"; "NO", "not such a place" ]

    String.concat
        "\n"
        [ yield $"Place: {name}. {description}"
          yield "Is this a hub, where the party could ask around and hear who needs help or pays for work?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

/// The opening page's brief (§6): the arc's situation, after the Narrator's usual opening request. Empty with no arc,
/// so the request is then as before.
let openingBrief (world: World) =
    match world.Arc with
    | Some arc when arc.Opening.Situation <> "" ->
        $"\nThis is already happening as the book opens: show it under way on this page, the people here in the middle of it, and the party arriving into it: {arc.Opening.Situation}"
    | _ -> ""

/// The Narrator's opening request in a sequel (#223), after the usual one. It does not quote the words code put at the page's
/// top (Sequel.recall): quoted, they were written again in 5 of 6 openings.
let sequelOpening =
    "\nThis page opens a new book about a party the reader knows. The time gone by since the earlier book, and who died in it, are told already, just above your words: begin with the place, and tell nothing of the time gone by. The party is rested and on its feet, and the earlier book is over: say nothing more of it, and begin the new story."

// ---------- What the arc adds to the Resolver's note and the plotter's request (§6, §7) ----------

/// The jobs on offer on the next page (#272). Whether the page took one is asked after it (`takenQuestion`).
let private jobLines (world: World) (page: int) =
    match SideQuests.offered world page with
    | [] -> []
    | hooks ->
        [ yield
              "JOBS ON OFFER HERE (the party's to ask about or leave: tell them of one only when they look for work or talk with whoever has it):"
          for hook in hooks do
              let holder =
                  match hook.Holder with
                  | ContactPerson id -> $"{world.Characters[id].Name} has it"
                  | ContactPlace _ -> "common talk or a notice here"

              yield $"- \"{hook.Title}\" ({holder}): {hook.Goal}"
          yield
              "When the party agrees to one, let the page show it plainly. The game writes that quest down itself: no StartQuest for a job of this list."
          if hooks.Length > 1 then
              yield
                  "Tell of them in this order. The party takes one job at a time: if it wants more than one, it begins with the one it names first, and the page says plainly that the others wait here." ]

/// The arc's lines in the Resolver's note on a turn page (`world`: before the page, `page`: its number): the cast the story may bring in,
/// the story's next turn when its cast is here, and the closing page. Never the throughline, the ending's later acts
/// or an unearned beat; the closing line asks the page to answer the ending question.
let noteLines (world: World) (page: int) =
    match world.Arc with
    | None -> []
    | Some arc when arc.Closed.IsSome -> []
    | Some arc ->
        if StoryArc.closing world then
            [ $"THE STORY ENDS ON THIS PAGE: whatever the party does, let this page bring the story to its close, answering this question: {arc.Ending}" ]
        else
            [ yield!
                  StoryArc.due world
                  |> List.map (fun entry ->
                      $"IF THE ACTION ALLOWS, THE STORY MAY BRING IN (use this exact name): {entry.Name}, {entry.Role}")
              match StoryArc.nextTurn world with
              | Some beat -> yield $"THE STORY'S NEXT TURN, if the party's action allows it here: {beat.What}"
              | None -> ()
              yield! jobLines world page ]

let private pressureWords (pressure: StoryArc.Pressure) =
    match pressure with
    | StoryArc.Low -> "the front far from its end"
    | StoryArc.Rising -> "the front rising"
    | StoryArc.Close -> "the front close to its end"

/// The arc's lines in the plotter's request (§7): the act's question with the tension level, the aim, the callback.
let plotLines (world: World) (pages: Page list) =
    match world.Arc, StoryArc.tension world with
    | Some arc, Some tension ->
        let act = StoryArc.tryAct tension.Act arc
        let cast = StoryArc.serving world |> Option.map _.Cast |> Option.defaultValue []

        let place = if tension.Safe then "a safe place" else "a place of danger"

        let front =
            tension.Front
            |> Option.map (fun pressure -> ", " + pressureWords pressure)
            |> Option.defaultValue ""

        [ yield ""
          yield "THE STORY'S DIRECTION (yours alone):"
          match act with
          | Some act -> yield $"- Act {tension.Act} of {tension.Of}: {act.Question} The party is in {place}{front}."
          | None -> ()
          match StoryArc.aim world with
          | Some beat ->
              yield $"- The story leans toward: {beat.What}"

              // Once its lead is known, where it waits when the party is elsewhere (smoke run, 17 Dec: nothing led the
              // party to a needed place).
              if beat.Opened.IsSome then
                  for key in beat.Needs do
                      match cast |> List.tryFind (fun entry -> entry.Key = key) with
                      | Some entry when
                          entry.Kind = CastPlace && entry.Bound.IsSome && not (StoryArc.present world entry)
                          ->
                          // A job waits; nothing leads the party back to it (#334).
                          if (World.servedSide world).IsSome then
                              yield $"- It waits at {entry.Name}."
                          else
                              yield $"- It waits at {entry.Name}: let the scene give the party a reason to go there."
                      | _ -> ()
          | None -> ()
          match StoryArc.callback pages with
          | Some(name, line) -> yield $"- Bring back: {name}, {line}"
          | None -> ()
          if tension.Safe then
              yield
                  "- The party is somewhere safe: the scene is a calm one (rest, talk, trade, a meeting), with no push to leave."
          elif (World.servedSide world).IsSome then
              yield "- The party may follow this or leave it: let the scene grow from what they do, with no push."
          else
              yield "- Let the scene move toward the story's direction or the act's question." ]
    | _ -> []
