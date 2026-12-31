/// The story arc (#211, docs/design/story-arc.md): the arc writer, the reviser, the beat and safe-place questions, and
/// the lines the arc adds to the Resolver's note and the plotter's request. New prompts, unmeasured until the step 1
/// spike and the step 4 A/B. Lines are joined with "\n" in code. No example phrasings (docs/holly-lessons.md).
module RPGGen.Engine.ArcPrompts

open System
open System.Text.RegularExpressions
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
      "Use the cast's exact names wherever you name them. Keep to the world's tone and limits. Build on what has already happened and never contradict it."
      Slice.goldOnly ]
    |> String.concat "\n"

let private partyLines (world: World) =
    world.Party
    |> List.choose (fun id -> World.tryCharacter id world)
    |> List.map (fun character -> $"- {character.Name}: {character.Concept}")

/// What the player asked for in the quest builder (#222) and who they picked from the library (#331), at the end of the
/// spine's request. The people and places are put in the cast by code (StoryArc.ofSpine). Nothing when nothing was asked
/// for, so the request is then as before.
let private askedFor (world: World) =
    match world.Brief, StoryArc.askedPeople world with
    | None, [] -> []
    | brief, people ->
        [ yield ""
          // People alone are a part of the story, not what it is about.
          yield
              (if brief.IsSome then
                   "WHAT THE PLAYERS ASKED FOR (build the story on it):"
               else
                   "WHAT THE PLAYERS ASKED FOR:")
          for brief in Option.toList brief do
              yield $"- The idea: {brief.Premise}"

              yield
                  $"- The main quest: {brief.MainQuest} The Throughline keeps this quest, and the Ending asks whether it is done."
          yield
              "- Already in the cast, so do not list them under Cast again. Give each a part in the story, and use these exact names in Present, Owner and Needs:"
          for person in people do
              yield $"  - {person.Name} (person){Slice.bracket person.Pronouns}: {person.Role}"
          for brief in Option.toList brief do
              for place in brief.Places do
                  let safety = if place.Safe then "a safe place" else "a dangerous place"
                  yield $"  - {place.Name} ({safety}): {place.About}" ]

/// What the arc writer knows, then what it is `asked`: the world as it is, with the story so far. `about` stands in its place in
/// the calls before a sequel's opening page (`sequelAbout`).
let private known (about: string option) (world: World) (pages: Page list) (asked: string list) =
    let asked = String.concat "\n" asked

    match about with
    | Some about -> $"{about}\n{asked}"
    | None -> Slice.planState world pages asked

/// `known`, then the party's lines, which `about` holds already.
let private knownWithParty (about: string option) (world: World) (pages: Page list) (asked: string list) =
    known
        about
        world
        pages
        [ if about.IsNone then
              yield ""
              yield "THE PARTY (never in the cast):"
              yield! partyLines world
          yield! asked ]

/// Call 1, the spine, before the opening page (or after the first turn page of a story with no arc): the story
/// starts at `start`, in the world as it is. `pages`: the story so far (only the opening page, or none).
let spineUser (about: string option) (world: World) (pages: Page list) (start: Location) =
    // A sequel's heroes may have done what they set out to do (#223).
    let tie = if about.IsNone then " Tie at least one act to a party member's concept." else ""

    knownWithParty
        about
        world
        pages
        [ yield ""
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
              $"The last act's turning point is the point at which the ending question can still go either way: something that happens, with the danger and what is at stake there before the party. Its sentence does not say how the question goes, and it is never a choice or deed of the party.{tie} Every name in Present, Owner and Needs is the exact name of an entry in your Cast: put anyone and anything you name there in the Cast."
          yield! askedFor world
          // Last, in the words that were tested (#482, docs/design/another-story.md).
          for trouble in Option.toList world.Trouble do
              yield ""
              yield $"The trouble at the heart of this story is {trouble}." ]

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
        let kind =
            character.Class |> Option.defaultValue (if World.isAnimal character then "animal" else "adventurer")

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
    | 4 -> "four"
    | 5 -> "five"
    | 6 -> "six"
    | other -> string other

/// The end of the spine's request in a story whose acts have lands of their own (#365). The lands are not named: the writer of
/// each act is told of its own (`actBrief`).
let landsNote (home: string) =
    $"\n\nWHERE: act 1 happens in {home}. Acts 2 and 3 each happen in another land, days away, that is settled later. So their turning points say what happens and to whom, and name no place, and the Cast holds no place for them."

let private newCastLine =
    "- Cast: only new people, creatures, places and things the beats need that the cast does not hold yet (Name, Role, Kind, Wants, Safety, Hub, Pronouns as before); an empty list if none."

let private beatWords =
    "What: one page-sized sentence saying what happens or what is there, in one place; never what the party does, finds, discovers or decides. Lead: what points the party there. Needs: the cast names it needs (a person, a creature, a place, a thing)."

/// Call 2, one act's node beats, with the story so far and the arc's fixed parts in view.
let detailUser (about: string option) (world: World) (pages: Page list) (arc: Arc) (act: Act) =
    let turn = StoryArc.turnOf act.Number arc |> Option.map _.What |> Option.defaultValue "(none yet)"

    knownWithParty
        about
        world
        pages
        [ yield ""
          yield "THE STORY'S SHAPE:"
          yield arcText arc
          yield ""
          yield $"WRITE NOW: act {act.Number} in detail. Its question: {act.Question} Its turning point: {turn}"
          yield
              $"- Beats: {countWord (StoryArc.nodesOf world)} node beats, different from each other, each a way toward the turning point that does not need the others. {beatWords}"
          yield newCastLine ]

let private routesAsked (beats: Beat list) =
    [ yield "WRITE NOW: three routes for each of these beats:"
      yield! beats |> List.map (fun beat -> $"- [{StoryArc.beatKey beat.Key}] {beat.What} (lead: {beat.Lead})")
      yield
          "Each route: Text, one sentence saying what the party could see, hear, find or be told that points toward the beat without stating it; Via, the cast name where the clue is, or anywhere for a rumour, a letter or a sign that can reach the party wherever they are. Put the three routes of a beat in different places, at least one of them anywhere or where the party already is." ]

// ---------- An act with a land of its own (#365, docs/design/map-acts-build.md section 3a-2) ----------
// Its writer is told what has happened, what this act is about, and the places and people it has, and nothing of the rest of
// the plan. Every other story's acts are asked for with `detailUser` and `routesUser`.

/// Where the story goes after an act: the next land by its name on the map, how far, and what the plan has the act there be
/// about: its question, and what its front wants (not whose it is).
type Onward =
    { Land: string
      Away: string
      Question: string
      Wants: string }

/// Where an act happens: the land's name on the map, how far it is and from where (None: the story began there), and its
/// places, each with what is there.
type Where =
    {
        /// The lands of the acts before it, each with its places.
        Behind: (string * (string * string) list) list
        Name: string
        Away: string option
        Places: (string * string) list
        Onward: Onward option
    }

let private peopleShown = 12
let private truthsShown = 8

/// What has happened before an act, as it was played: for the writer of the acts after the first.
let private before (world: World) (pages: Page list) (arc: Arc) (act: Act) (cast: CastEntry list) =
    let placeName id = World.tryLocation id world |> Option.map _.Name |> Option.defaultValue "somewhere"

    let told =
        arc.Beats
        |> List.choose (fun beat -> beat.Reached |> Option.map (fun page -> page, beat))
        |> List.sortBy fst
        |> List.map (fun (page, beat) ->
            let at = (Evolve.ofPages (List.truncate (page + 1) pages)).PartyLocation

            let line =
                pages
                |> List.tryItem page
                |> Option.map (fun page -> $" On that page: {page.Summary}")
                |> Option.defaultValue ""

            $"- At {placeName at}: {beat.What}{line}")

    let found, hidden =
        world.Notebook.Secrets
        |> List.map (fun secret -> secret, $"- {secret.Truth}")
        |> List.partition (fst >> Notebook.earned)

    let newest (lines: (Secret * string) list) = lines |> List.map snd |> List.skip (max 0 (lines.Length - truthsShown))

    // The plan's people first, then whoever is no longer indifferent.
    let people =
        let ofPlan =
            arc.Cast
            |> List.choose (fun entry ->
                match StoryArc.entityOf entry with
                | Some(Character id) -> World.tryCharacter id world |> Option.map (fun person -> person, entry.Role)
                | _ -> None)

        let others =
            world.Characters.Values
            |> Seq.filter (fun person ->
                person.Kind = NonPlayer
                && (person.Life = Dead || person.Attitude <> Indifferent)
                && ofPlan |> List.forall (fun (other, _) -> other.Id <> person.Id))
            |> Seq.map (fun person -> person, person.Concept)
            |> Seq.toList

        ofPlan @ others
        |> List.filter (fun (person, _) -> not (List.contains person.Id world.Party))
        |> List.truncate peopleShown
        |> List.map (fun (person, role) ->
            let now =
                if person.Life = Dead then
                    "dead"
                else
                    $"{person.Attitude} to the party; stayed at {placeName person.Location}"

            $"- {person.Name}{Slice.bracket person.Pronouns}: {role.TrimEnd('.')}. Now: {now}.")

    let owed =
        [ for quest in world.Quests.Values do
              match quest.Status with
              | Active -> $"- Still open: {quest.Title}. {quest.Goal}"
              | Completed outcome -> $"- Done: {quest.Title} ({outcome})"
              | Failed outcome -> $"- Failed: {quest.Title} ({outcome})"
          for promise in Promises.opened world do
              let what =
                  promise.Item
                  |> Option.bind world.Items.TryFind
                  |> Option.map _.Name
                  |> Option.defaultValue (Gold.words promise.Amount)

              let from = World.tryCharacter promise.From world |> Option.map _.Name |> Option.defaultValue "somebody"
              $"- {from} owes the party {what}, for {promise.For}" ]

    let section (title: string) (lines: string list) = if lines.IsEmpty then [] else "" :: title :: lines

    [ yield $"WHAT CAME BEFORE. All of it is past, and its places lie behind the party:"
      yield! Slice.storySoFar (Slice.withShortAccount pages) |> List.filter ((<>) "")
      yield! section "THE STORY'S EVENTS SO FAR, and where each happened:" told
      yield! section "WHAT THE PARTY HAS FOUND OUT:" (newest found)
      yield! section "WHAT THEY HAVE NOT FOUND OUT:" (newest hidden)
      yield! section "WHOM THEY MET:" people
      yield! section "WHAT IS OPEN AND WHAT IS DONE:" owed
      match List.tryLast pages |> Option.map PlayersView.ownWords with
      | Some words when not (String.IsNullOrWhiteSpace words) ->
          yield! section $"THE PAGE THAT ENDED ACT {act.Number - 1}:" [ words.Trim() ]
      | _ -> () ]

/// Everything the writer of this act is told but what to write. `cast`: who and what it may use (`NextLand.available`).
let private actBrief (world: World) (pages: Page list) (arc: Arc) (act: Act) (where: Where) (cast: CastEntry list) =
    let wanting = if act.Front.Wants = "" then "" else $", wanting {act.Front.Wants.TrimEnd('.')}"

    let away =
        where.Away
        |> Option.map (fun away -> $", {away}, where the party has never been")
        |> Option.defaultValue ""

    [ yield worldLine world.Bible
      yield ""
      yield "THE PARTY (never in the cast):"
      yield! partyLines world
      yield ""
      yield $"WHAT THE STORY IS ABOUT: {arc.Throughline}"
      yield $"THE QUESTION THAT ITS END ANSWERS: {arc.Ending}"
      yield ""
      if act.Number = 1 then
          yield $"AS THE BOOK OPENS: {arc.Opening.Situation}"
      else
          yield! before world pages arc act cast
      yield ""
      yield $"THIS ACT, act {act.Number} of {arc.Acts.Length}: {act.Question} Its front: {act.Front.Name}{wanting}."
      yield ""
      yield $"WHERE IT HAPPENS: {where.Name}{away}. Its places:"
      yield! where.Places |> List.map (fun (name, description) -> $"- {name}: {description}")
      let others = cast |> List.filter (fun entry -> where.Places |> List.forall (fst >> (<>) entry.Name))

      if not others.IsEmpty then
          yield ""
          yield "WHO AND WHAT ELSE CAN BE IN IT:"
          yield! castLines { arc with Cast = others } ]

/// Call 2 for an act with a land of its own: its node beats and, last, its turning point. `idea`: what the plan had in mind
/// for that.
let actUser
    (world: World)
    (pages: Page list)
    (arc: Arc)
    (act: Act)
    (where: Where)
    (cast: CastEntry list)
    (idea: string option)
    =
    let nodes = StoryArc.nodesOf world

    String.concat
        "\n"
        [ yield! actBrief world pages arc act where cast
          yield ""
          yield $"WRITE NOW: the events of act {act.Number}."
          yield
              $"- Beats: {countWord (nodes + 1)}, different from each other. The first {countWord nodes} are node beats, each a way toward the last that does not need the others. The last is the act's turning point, its key event. {beatWords} Place: where it happens, one of the places above in {where.Name}. What names that place, and all of it happens there: of the lands left behind it shows what has reached this place, never what happens back there. Needs holds no place. Each comes from someone's aim or something's trouble that is in the story already."
          match idea with
          | Some idea ->
              yield
                  $"- What the plan had in mind for the turning point, before its place was known: {idea} Keep what it is about and what it decides, and have it happen at its Place."
          | None -> ()
          match where.Onward with
          | Some onward ->
              yield
                  $"- The way on: the turning point, and no other beat, gives the party a reason to go on to {onward.Land}, a land {onward.Away} from here, and somebody or something in it tells of {onward.Land} by name. It happens here and not there. Never that the party goes, or must."

              let wants = if onward.Wants = "" then "" else $" What somebody there wants: {onward.Wants}"

              yield
                  $"- What the next act is about, in {onward.Land}: {onward.Question}{wants} That belongs to {onward.Land} and to later: it does not happen here, and nobody here explains it."
          // The land of the next act is gone (`NextLand.settled`).
          | None when act.Number < arc.Acts.Length ->
              yield
                  "- The way on: the turning point gives the party a reason to go on with the story in this land. It does not settle the question that the story's end answers."
          | None ->
              yield
                  "- The end: the turning point is the point at which the question that the story's end answers can still go either way: something that happens, with the danger and what is at stake there before the party. Its sentence does not say how the question goes, and it is never a choice or deed of the party."
          yield newCastLine ]

/// Call 3 for an act with a land of its own.
let actRoutesUser
    (world: World)
    (pages: Page list)
    (arc: Arc)
    (act: Act)
    (where: Where)
    (cast: CastEntry list)
    (beats: Beat list)
    =
    String.concat "\n" [ yield! actBrief world pages arc act where cast; yield ""; yield! routesAsked beats ]

/// Where an event with no place happens (#469, docs/design/event-place.md, arm Q): a closed question.
let whereRule =
    "You read the plan of a story and say where one of its events happens. You answer with one word."

let whereNone = "NONE"

/// In which of these lands do an event's words happen (#365)? `place`: where code has it. The answer words are in the order of
/// the lands. A plan's words may name a land left behind; what counts is what they show.
let landQuestion (lands: (string * (string * string) list) list) (words: string list) (place: string) (event: string) =
    String.concat
        "\n"
        [ yield "These lands lie days apart from each other."
          for name, places in lands do
              yield ""
              yield name.ToUpperInvariant()
              yield! places |> List.map (fun (place, description) -> $"- {place}: {description}")
          yield ""
          yield $"What happens, planned for {place}: {event}"
          yield ""
          yield
              "In which land must somebody stand to see all of this with their own eyes? A land that is only spoken of, or that a person or a thing has come from, does not count."
          for word, (name, _) in List.zip words lands do
              yield $"{word}: {name}"
          yield $"""Answer with one word: {String.concat ", " words}.""" ]

/// After an act's own request: this one event again, since something in it happens in another land.
let oneAgain (where: Where) (place: string) (what: string) =
    let onward =
        match where.Onward with
        | Some onward when what.Contains(onward.Land, StringComparison.OrdinalIgnoreCase) ->
            $" It is the turning point, and still tells of {onward.Land} by name."
        | _ -> ""

    $"\n\nWRITE ONLY ONE BEAT NOW: the one at {place}. Its last draft was: {what}\nSomething in it happens in another land, days away. Write it again so that everything it shows is at {place} in {where.Name}. A land left behind may be spoken of, feared for, or have sent somebody or something here.{onward}"

/// `places`: in the order asked, one answer word each. `start`: the start's name and what is there.
let whereQuestion
    (arc: Arc)
    (start: string * string)
    (cast: CastEntry list)
    (places: CastEntry list)
    (words: string list)
    (event: string)
    =
    let name, there = start

    String.concat
        "\n"
        [ yield $"THE STORY: {arc.Throughline}"
          yield $"THE START, where the party stands: {name}. {there}"
          yield "THE CAST:"
          for entry in cast |> List.filter (fun entry -> entry.Key <> arc.Opening.Place) do
              yield $"- {entry.Name}: {entry.Role}"
          yield ""
          yield $"THE EVENT: {event}"
          yield ""
          yield "Where does this event happen?"
          for word, place in List.zip words places do
              yield $"{word}: {place.Name}"
          yield $"{whereNone}: at none of these places"
          yield "" ]

/// Call 3, routes: three for each of these beats, each sited on a cast name or anywhere.
let routesUser (about: string option) (world: World) (pages: Page list) (arc: Arc) (beats: Beat list) =
    known
        about
        world
        pages
        [ yield ""; yield "THE STORY'S SHAPE:"; yield arcText arc; yield ""; yield! routesAsked beats ]

let private causeText (cause: Revision) (arc: Arc) =
    match cause with
    | BeatLost key ->
        let what = StoryArc.tryBeat key arc |> Option.map _.What |> Option.defaultValue (StoryArc.beatKey key)

        $"A beat can no longer happen as written, because someone or something it needs is dead or destroyed: [{StoryArc.beatKey key}] {what}. Let the story reach its point another way: give the beat to someone else (Recasts), reword it, or, if it was the turning point, make a node beat of its act the turning point (Turns)."
    | FrontStopped number ->
        $"The owner of act {number}'s front is dead. Someone may take the plan on (Owners), or the act goes on without a front."
    // Only in the logs of older stories: no front fills any more (#339), and an event that waits is not asked about (#592).
    | FrontFilled _
    | Drift _ -> ""
    | ActBreak number ->
        $"Act {number} has just ended. Adjust the acts to come to fit what happened: reword their beats, move or add beats, change who owns a front, and if the story has truly changed course, reword the throughline and the ending question."

/// The reviser's request (§8): the trigger, the arc's future, what is already true, the story so far.
let reviseUser (world: World) (pages: Page list) (arc: Arc) (cause: Revision) =
    let arc = PlayersView.arcAsMet pages world arc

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

    Slice.planState world pages
    <| String.concat
        "\n"
        [ yield ""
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

let wayOnFailed (land: string) =
    $"it does not tell of {land}: let somebody or something in it tell of {land} by name, and why what is wrong here leads there"

/// An event whose words do not name its place: most, as the place is given beside them.
let withPlace (place: string) (what: string) = $"At {place}: {what}"

/// A turning point whose writer left the way on out.
let withWayOn (onward: Onward) (what: string) =
    $"{what.TrimEnd().TrimEnd('.')}. Somebody there says that the trouble leads on to {onward.Land}, {onward.Away}."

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

/// The answers of the choosing question for `count` jobs: a letter for each, in the note's order, or NONE.
let chosenWords (count: int) = ([ "A"; "B"; "C" ] |> List.truncate count) @ [ "NONE" ]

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

/// The opening page's record (#433): where the story began and with whom, then the event `openingBrief` asked for. Every
/// later step reads the record, not the page. The Journal shows it, so an event stays off when it names what the page left
/// out: somebody hidden in the world, or one of the arc's cast, who may not be in the world yet.
let openingRecord (world: World) (page: Page) =
    /// In any case, "Tide" in "Tide-Takers" too.
    let says (text: string) (word: string) =
        Regex.IsMatch(text, Cues.boundedPattern "A-Za-z0-9" word, RegexOptions.IgnoreCase)

    match world.Arc with
    | Some arc when arc.Opening.Situation <> "" ->
        let event = arc.Opening.Situation

        /// The event names it, with a word that the page does not say.
        let leftOut (entry: CastEntry) =
            PlayersView.named entry.Name event
            && Cues.namingWords entry.Name
               |> List.exists (fun word -> says event word && not (says $"{page.Summary}\n{page.Narration}" word))

        if PlayersView.namesHidden (PlayersView.seen [ page ] "" world) event || List.exists leftOut arc.Cast then
            page.Summary
        else
            $"{page.Summary} As it began: {event}"
    | _ -> page.Summary

/// The Narrator's opening request in a sequel (#223), after the usual one. It does not quote the words code put at the page's
/// top (Sequel.recall): quoted, they were written again in 5 of 6 openings.
let sequelOpening =
    "\nThis page opens a new book about a party the reader knows. The time gone by since the earlier book, and who died in it, are told already, just above your words: begin with the place, and tell nothing of the time gone by. The party is rested and on its feet, and the earlier book is over: say nothing more of it, and begin the new story."

// ---------- What the arc adds to the Resolver's note and the plotter's request (§6, §7) ----------

/// The jobs on offer here that the party knows of (#272). Whether the page took one is asked after it (`takenQuestion`).
/// One that nobody has told yet is not among them: `JobOffer` says when it is told.
let private jobLines (world: World) (page: int) =
    match SideQuests.known world page with
    | [] -> []
    | hooks ->
        [ yield
              "JOBS ON OFFER HERE (told already: the party's to take or leave; nobody tells of one again unless the party asks):"
          for hook in hooks do
              let holder =
                  match hook.Holder with
                  | ContactPerson id -> $"{world.Characters[id].Name} has it"
                  | ContactPlace _ -> "common talk or a notice here"

              let why = hook.Place |> Option.map (fun place -> $" Why: {place.Why}") |> Option.defaultValue ""

              let carried =
                  hook.Place
                  |> Option.bind _.Carried
                  |> Option.bind world.Items.TryFind
                  |> Option.map (fun item -> $" The party gets the {item.Name} to carry when it says yes.")
                  |> Option.defaultValue ""

              yield $"- \"{hook.Title}\" ({holder}): {hook.Goal}{why} {SideQuests.payWords world hook.Pay}{carried}"
          yield
              "When the party agrees to one, let the page show it plainly. The game writes that quest down itself: no StartQuest for a job of this list." ]

let private givenOn (page: int) (world: World) = world.Tellings |> List.tryHead |> Option.exists (snd >> (=) page)

/// The arc's lines in the Resolver's note on a turn page (`world`: before the page, `page`: its number): the cast the story may bring in,
/// and the story's next turn when its cast is here. Never the throughline, the ending's later acts or an unearned beat.
let noteLines (world: World) (page: int) =
    match world.Arc with
    | None -> []
    | Some arc when arc.Closed.IsSome -> []
    // Nothing of an act in another land comes here (#365).
    | Some _ when World.isAbroad world && world.Serving.IsNone -> jobLines world page
    | Some _ ->
        [ yield!
              StoryArc.due world
              |> List.map (fun entry ->
                  $"IF THE ACTION ALLOWS, THE STORY MAY BRING IN (use this exact name): {entry.Name}, {entry.Role}")
          // An event told at its place on this page (#469) is this page's turn of the story.
          // A beat that waits at a place is given to a page there, once, and no other way (#469).
          match
              StoryArc.nextTurn world
              |> Option.filter (fun beat -> not (givenOn page world) && not (StoryArc.waitsAtPlace world beat))
          with
          | Some beat -> yield $"THE STORY'S NEXT TURN, if the party's action allows it here: {beat.What}"
          | None -> ()

          yield! jobLines world page ]

/// A next book's plan whose dangers sound like the finished book's, sent back once (docs/design/deed-turns.md).
let echoNote (echoes: (string * string) list) =
    let lines = echoes |> List.map (fun (name, old) -> $"- {name} sounds like {old}.")

    "\n\nSOME DANGERS OF YOUR LAST DRAFT SOUND LIKE ONES OF THE EARLIER BOOK, WHICH ARE OVER:\n"
    + String.concat "\n" lines
    + "\nWRITE THE WHOLE DRAFT AGAIN with other dangers in their place: other names, and nothing of the old ones in them."

let openRule =
    "You help run a D&D storybook. You read one planned event and the question that the story answers, and say whether the event itself already answers the question. A danger that stands there, grows or threatens does not answer it."

/// Does the last act's moment settle the story's question by itself (docs/design/deed-turns.md)? YES: it is sent back once.
let openQuestion (ending: string) (what: string) (order: string list) =
    let options =
        Map
            [ "YES", "it says how the question goes: it is saved or lost, won or over"
              "NO", "the question can still go either way after it" ]

    [ $"The question: {ending}"
      $"The event: {what}"
      "Is the question answered once this event has happened?" ]
    @ QuestionPrompts.optionLines options order
    @ [ QuestionPrompts.oneWord order ]
    |> String.concat "\n"

let rewordUser (ending: string) (what: string) =
    $"One event of a D&D story's plan has to be written again.\n\nTHE QUESTION THAT THE STORY'S END ANSWERS: {ending}\nTHE EVENT: {what}\n\nThe event says how the question goes, so nothing is left for the party to do. WRITE NOW: What, one sentence of at most 25 words. The same people and things in the same place, stopped at the point where the question can still go either way: the danger and what is at stake are there before the party. Do not say how it goes, and never what the party does."

/// Whoever owns an act's danger and died before the party at another time than its great moment, so that no deed there says so: the
/// page, in its own summary. Without it a book whose danger the heroes killed early closed as if they had never learned the end.
let private diedEarly (world: World) (arc: Arc) (pages: Page list) (act: Act) : string option =
    act.Front.Owner
    |> Option.bind (StoryArc.characterOf arc)
    |> Option.filter (fun owner -> not ((Deeds.beaten world).Contains owner))
    |> Option.bind (fun owner -> World.tryCharacter owner world)
    |> Option.filter (fun owner -> owner.Life = Dead)
    |> Option.bind (fun owner ->
        pages
        |> List.tryFindBack (_.Events >> List.contains (LifeChanged(owner.Id, Dead)))
        |> Option.filter (fun page ->
            // Not one who died where the party was not: no page has told that.
            let there = pages |> List.takeWhile (fun other -> other.Number <= page.Number) |> Evolve.ofPages

            World.tryCharacter owner.Id there |> Option.exists (fun dead -> dead.Location = there.PartyLocation))
        |> Option.map (fun page -> $"{owner.Name} died on page {page.Number}: {page.Summary}"))

/// The last note of the Resolver's request on the book's last page (#569, docs/design/last-page.md), empty on every other: the
/// story's question, and what the log knows of it: what the heroes did at each act's great moment and what came of it
/// (docs/design/deed-turns.md), and in the players' own words the summary of the page that settled it, never the plan's words for the
/// event. `world`: before the page.
let lastPageNote (world: World) (pages: Page list) =
    match world.Arc with
    | Some arc when StoryArc.mayClose world world ->
        let known =
            StoryArc.settledOn world arc
            |> Option.bind (fun number -> pages |> List.tryFind (fun page -> page.Number = number))
            |> Option.map (fun page -> $"\nWhat came of it, on page {page.Number}: {page.Summary}")
            |> Option.defaultValue ""

        let lines =
            arc.Acts
            |> List.collect (fun act ->
                [ Deeds.told world act.Number; diedEarly world arc pages act ]
                |> List.choose id
                |> List.map (fun line -> $"\n- Act {act.Number}: {line}"))

        let deeds =
            if lines.IsEmpty then
                ""
            else
                "\nWHAT THE PARTY DID WHEN IT CAME TO IT, act by act:" + String.concat "" lines

        // What they did about the last moment is the answer, and no roll of this page changes it.
        let answer =
            match Deeds.wentWell world arc.Acts.Length with
            | Some true ->
                "it went well for them, by what they did in the last act, which came off. Say what they won. It is won for good: a roll that fails on this page costs them something small and takes nothing of it back."
            | Some false ->
                "it went badly for them, as what they did in the last act failed. Say what is lost. It is lost for good: a roll that comes off on this page saves something small and wins nothing of it back."
            | None ->
                "what they have won or lost, as the pages so far show it. If the pages do not show the answer, it says that they never learned it."

        $"\n\nTHIS IS THE LAST PAGE OF THE BOOK.\nThe question of the whole story: {arc.Ending}{deeds}{known}\nOn this page the Beat has one more sentence, and it comes first. It begins with \"In the end\" and answers the question of the whole story for the party: {answer} After it, tell what comes of the player's words, finished within the page.\nNothing begins on this page: no danger, no arrival, no find, no new sound, person or place."
    | _ -> ""

/// What is really so, for the Resolver of a campaign file's story, on every page (#515). "" for any other story. The
/// storyteller is never sent it. Nor has the book's last page it (#569): that answers from what the pages have shown, and what the
/// party never learned stays untold. `world`: before the page.
let truthNote (world: World) =
    match world.Arc |> Option.bind _.Truth with
    | None -> ""
    | Some _ when StoryArc.mayClose world world -> ""
    | Some truth ->
        $"""

WHAT IS REALLY SO (secret: the players must find it out for themselves):
{truth}
- Never tell it: not in the Beat, not in what anybody says, not in a fact, a line of lore or a thing. The same holds for what the state says of a person that the party has not been told. Only what the notes give for this page may tell a part of it, and no more than their own words say: a clue, what the party has earned or finds, what a person they won over tells, an event, or the story's close.
- Never write anything against it, and give no other cause for what the party meets. Where a note goes against it, this holds. When they look into it and the notes give no answer, tell what they see and hear, and leave the cause open."""

/// The arc's lines in the plotter's request (§7): the act's question with the place's safety, the aim, the callback.
let plotLines (world: World) (pages: Page list) =
    match world.Arc, StoryArc.tension world with
    | Some arc, Some tension ->
        let act = StoryArc.tryAct tension.Act arc
        let cast = StoryArc.serving world |> Option.map _.Cast |> Option.defaultValue []

        let place = if tension.Safe then "a safe place" else "a place of danger"

        [ yield ""
          yield "THE STORY'S DIRECTION (yours alone):"
          match act with
          | Some act -> yield $"- Act {tension.Act} of {tension.Of}: {act.Question} The party is in {place}."
          | None -> ()
          match StoryArc.aim world with
          | Some _ when World.isAbroad world && world.Serving.IsNone -> ()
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
                          yield $"- It waits at {entry.Name}: let the scene give the party a reason to go there."
                      | _ -> ()
          | None -> ()
          match StoryArc.callback pages with
          | Some(name, line) -> yield $"- Bring back: {name}, {line}"
          | None -> ()
          if tension.Safe then
              yield
                  "- The party is somewhere safe: the scene is a calm one (rest, talk, trade, a meeting), with no push to leave."
          else
              yield "- Let the scene move toward the story's direction or the act's question." ]
    | _ -> []
