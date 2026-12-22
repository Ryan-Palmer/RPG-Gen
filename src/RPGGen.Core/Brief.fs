/// The quest builder (#222, docs/design/quest-builder.md): a short talk before a new story that ends in a `QuestBrief`.
/// Code owns the questions, their words and order, and what a brief must hold; the model picks from lists and fills gaps.
module RPGGen.Core.Brief

/// The worded questions, in the order they are asked. The scale is asked last, with buttons.
[<RequireQualifiedAccess>]
type Topic =
    | World
    | Quest
    | People
    | Places

let topics = [ Topic.World; Topic.Quest; Topic.People; Topic.Places ]

let question (topic: Topic) =
    match topic with
    | Topic.World -> "What kind of world is it?"
    | Topic.Quest -> "What is the tale about?"
    | Topic.People -> "Who will the party meet?"
    | Topic.Places -> "Where should the tale go?"

/// Something an answer may leave open: at most one is asked about, picked by the model.
[<RequireQualifiedAccess>]
type Gap =
    | Power
    | Magic
    | Mood
    | Opponent
    | Stakes
    | Reason
    | Side
    | Want
    | Manner
    | Danger
    | Draw
    | Sight

let gaps (topic: Topic) =
    match topic with
    | Topic.World -> [ Gap.Power; Gap.Magic; Gap.Mood ]
    | Topic.Quest -> [ Gap.Opponent; Gap.Stakes; Gap.Reason ]
    | Topic.People -> [ Gap.Side; Gap.Want; Gap.Manner ]
    | Topic.Places -> [ Gap.Danger; Gap.Draw; Gap.Sight ]

let followUp (gap: Gap) =
    match gap with
    | Gap.Power -> "Who holds the power there, and who wants it?"
    | Gap.Magic -> "Is magic common or rare, and what does it cost?"
    | Gap.Mood -> "Should the tale feel light, grim, or somewhere between?"
    | Gap.Opponent -> "Who or what stands in the way?"
    | Gap.Stakes -> "What is lost if nobody acts?"
    | Gap.Reason -> "Why does it fall to this party?"
    | Gap.Side -> "Friend, rival or foe?"
    | Gap.Want -> "What do they want?"
    | Gap.Manner -> "What are they like to meet?"
    | Gap.Danger -> "Is it safe to stop there, or dangerous?"
    | Gap.Draw -> "What would bring the party there?"
    | Gap.Sight -> "What do they see there first?"

/// One topic's answer in the player's words, with their answer to its follow-up.
type Answer =
    { Topic: Topic
      Words: string
      FollowUp: (Gap * string) option }

/// The talk so far. A topic with no answer is left to the storyteller; no scale chosen reads as `Full`.
type Talk =
    { Answers: Answer list
      Scale: StoryScale option }

/// The longest answer to one question.
let maxWords = 500

let maxPeople = 3

let maxPlaces = 3

/// Some words on one line: every run of white space (line breaks of any kind too) is one space, so a field cannot add
/// lines of its own to a request.
let oneLine (text: string) =
    System.String.Join(" ", text.Split(([||]: char[]), System.StringSplitOptions.RemoveEmptyEntries))

/// What is wrong with a talk, one line each. An empty talk has no brief to write: the story is begun without one.
let talkProblems (talk: Talk) =
    let said = talk.Answers |> List.map _.Topic

    let tooLong (words: string) = words.Length > maxWords

    [ if talk.Answers.IsEmpty && talk.Scale.IsNone then
          "nothing was asked for"
      if (List.distinct said).Length < said.Length then
          "a question is answered twice"
      if
          talk.Answers
          |> List.exists (fun answer -> tooLong answer.Words || answer.FollowUp |> Option.exists (snd >> tooLong))
      then
          $"an answer is longer than {maxWords} characters" ]

/// The brief as the model writes it (the scale is the player's).
type Draft =
    { Premise: string
      MainQuest: string
      People: BriefPerson list
      Places: BriefPlace list }

let private lineProblems (what: string) (limit: int) (text: string) =
    if text.Trim() = "" then [ $"{what} is empty" ]
    elif text.Trim().Length > limit then [ $"{what} is longer than {limit} characters" ]
    else []

/// Every reason a brief cannot begin a story, one line each.
let problems (brief: QuestBrief) =
    let names = (brief.People |> List.map _.Name) @ (brief.Places |> List.map _.Name)

    let entry (kind: string) (name: string) (line: string) =
        lineProblems $"a {kind}'s name" Creation.maxName name
        @ (if name.Trim() <> "" && (StoryArc.nameWords name).IsEmpty then
               [ $"a {kind}'s name needs a letter or digit" ]
           else
               [])
        @ lineProblems $"{name.Trim()}'s line" StoryArc.maxLine line

    lineProblems "the premise" StoryArc.maxLine brief.Premise
    @ lineProblems "the main quest" StoryArc.maxLine brief.MainQuest
    @ (if brief.People.IsEmpty || brief.People.Length > maxPeople then
           [ $"the brief names 1 to {maxPeople} people" ]
       else
           [])
    @ (if brief.Places.IsEmpty || brief.Places.Length > maxPlaces then
           [ $"the brief names 1 to {maxPlaces} places" ]
       else
           [])
    @ (brief.People |> List.collect (fun person -> entry "person" person.Name person.Nature))
    @ (brief.Places |> List.collect (fun place -> entry "place" place.Name place.About))
    @ (names
       |> List.countBy StoryArc.nameWords
       |> List.filter (fun (words, count) -> not words.IsEmpty && count > 1)
       |> List.map (fun (words, _) -> $"""the brief names "{String.concat " " words}" twice"""))

/// The brief with every field on one line. Whatever comes from outside is cleaned before it is checked.
let clean (brief: QuestBrief) : QuestBrief =
    { brief with
        Premise = oneLine brief.Premise
        MainQuest = oneLine brief.MainQuest
        People =
            brief.People
            |> List.map (fun person ->
                { Name = oneLine person.Name
                  Nature = oneLine person.Nature })
        Places =
            brief.Places
            |> List.map (fun place ->
                { place with
                    Name = oneLine place.Name
                    About = oneLine place.About }) }

/// Nobody and nowhere in the tale can have a party member's name: the arc never casts a party member.
let partyProblems (party: string list) (brief: QuestBrief) =
    (brief.People |> List.map _.Name) @ (brief.Places |> List.map _.Name)
    |> List.filter (fun name -> party |> List.exists (StoryArc.sameName name))
    |> List.map (fun name -> $"{name.Trim()} is in the party and in the tale you asked for: rename one")

/// The brief of a draft, or its problems.
let ofDraft (scale: StoryScale) (draft: Draft) : Result<QuestBrief, string list> =
    let brief =
        clean
            { Premise = draft.Premise
              MainQuest = draft.MainQuest
              People = draft.People
              Places = draft.Places
              Scale = scale }

    match problems brief with
    | [] -> Ok brief
    | found -> Error found
