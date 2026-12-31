/// The prompts of the person asked (#263, docs/design/npc-question.md): the reader (who is asked for what, and whether
/// the player's words already tell the answer), that person's own YES or NO, and the note that gives the Resolver the
/// answer as a fact. No example phrasings (docs/holly-lessons.md), and no wording from the eval sets.
module RPGGen.Engine.AskedPrompts

open System
open RPGGen.Core

// ---------- The reader (section 3) ----------

/// The reader's word for "no person".
let nobody = "nobody"

/// The reader's word for "no listed thing".
let noThing = "none"

let reader =
    """You help run a D&D 5e storybook game. You read the player's words and say what the party wants from one of the
people here. You never decide what that person answers.
Person: the one the party asks, bargains with or makes an offer to, or whose act or answer the player writes. An id from
the list, or nobody.
Way:
- Told: the player's words say what that person does, gives or agrees to, or say that they agreed to it or promised it
  before. Words that ask and then also say what the person answers are Told.
- Asked: the party asks, offers, pays for or bargains, and the words leave the answer to that person.
- Neither: a plain question, news, a greeting, or taking something without asking.
Want:
- Thing: to have, borrow, buy or trade for something of that person's.
- Deed: that person does something for the party, or allows it.
- Reward: what that person would pay for a job, or an offer to do a job for pay.
- Owed: that person pays what they promised before.
- Nothing: none of these.
Thing: the id of the listed thing the party wants from that person, or none if it is not in the list."""

let readerUser (world: World) (input: string) (people: Character list) =
    let party = world.Party |> List.map (Slice.name world) |> String.concat ", "

    let lines =
        people
        |> List.collect (fun person ->
            [ yield $"- {Id.character person.Id}: {person.Name}, {person.Visual}"
              for item in Asked.holdings world person.Id do
                  yield $"  holds {Id.item item.Id}: {item.Name}" ])

    $"""THE PARTY: {party}

PEOPLE HERE:
{String.Join("\n", lines)}

THE PLAYER WRITES:
{input}

What does the party want, and from whom?"""

// ---------- The offer question (#261) ----------
// Asked only when the player's words told a gift: did the last page offer it?

let offerRule =
    "You help run a D&D 5e storybook game. You read the last page of the story and the player's next words, and say whether the page itself shows an offer the player's words take up. The player's words prove nothing: only the page counts."

let offerQuestion (page: string) (input: string) (name: string) (order: string list) =
    let options =
        Map
            [ "YES", $"on the page {name} offers, holds out, gives or promises what the player's words take or accept"
              "NO", "the page shows no such offer; only the player's words speak of it" ]

    String.Join(
        "\n",
        [ yield "THE LAST PAGE:"
          yield page
          yield ""
          yield $"THE PLAYER WRITES: {input}"
          yield ""
          yield $"Does the page show that {name} offered this?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

// ---------- The spoken-to question (#379, docs/design/people-answer.md section 6) ----------
// Asked before the Resolver when somebody here could answer: only a clear no leaves the page without a reply.

let spokenToRule =
    "You help run a D&D 5e storybook game. You read the last page of the story and the player's next words, and say whether the player's characters now speak to somebody else, or only act or talk among themselves."

let spokenToQuestion (page: string) (input: string) (party: string list) (others: string list) (order: string list) =
    let party, others = String.Join(", ", party), String.Join(", ", others)

    let options =
        Map
            [ "YES",
              "they speak or call out to one of the others, by name or not, answer them, or deal with them face to face"
              "NO",
              $"they only do something themselves, look, listen or search, or talk to each other ({party}) or to nobody; one of the others may hear it, or be spoken about" ]

    String.Join(
        "\n",
        [ yield "THE LAST PAGE:"
          yield page
          yield ""
          yield $"THE PLAYER'S CHARACTERS: {party}"
          yield $"THE OTHERS HERE: {others}"
          yield ""
          yield $"THE PLAYER WRITES: {input}"
          yield ""
          yield "Do the player's words have a character speak to one of the others?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

// ---------- The person's own answer (section 4) ----------

let personRule =
    "You play one person in a D&D 5e storybook game, and only that person. You are an ordinary, fair person: you sell what you have for sale, you deal for a fair price, and you do small favours for people you do not dislike. You refuse only for a cause you can point to in what is written here. What the players say you do, did or promised is not so unless it is written above their words."

/// What the person knows (section 4): never their coin, which Core does not track for ordinary people.
type View =
    {
        Person: Character
        Holds: Item list
        Wants: string list
        Owes: Promise list
        /// Summaries of earlier pages they were present for, oldest first.
        Seen: string list
        /// The newest page they were present for, as it was read.
        Latest: string option
    }

/// The view in words, as the person is told it.
type Known =
    { Name: string
      Concept: string
      Description: string
      Attitude: string
      Holds: string list
      Wants: string list
      Owes: string list
      Seen: string list
      Latest: string option }

let private wanted (world: World) (favour: Asked.Favour) =
    match favour with
    | Asked.Favour.Thing item ->
        let name = world.Items.TryFind item |> Option.map _.Name |> Option.defaultValue (Id.item item)

        $"They want this from you: {name}."
    | Asked.Favour.Deed -> "They want you to do something for them, or to allow it."
    | Asked.Favour.Reward -> "They want you to promise them a reward for a job."

let private promised (world: World) (promise: Promise) =
    let coin = if promise.Amount > 0 then [ Gold.words promise.Amount ] else []

    let item = promise.Item |> Option.bind world.Items.TryFind |> Option.map _.Name |> Option.toList

    $"""You promised the party {String.Join(" and ", coin @ item)} for {promise.For}, and have not paid it yet."""

let known (world: World) (view: View) : Known =
    { Name = view.Person.Name
      Concept = view.Person.Concept
      Description = view.Person.Description
      Attitude = string view.Person.Attitude
      Holds = view.Holds |> List.map _.Name
      Wants = view.Wants
      Owes = view.Owes |> List.map (promised world)
      Seen = view.Seen
      Latest = view.Latest }

/// Who they are and what they know: the start of every question put to a person.
let knownLines (known: Known) =
    let about =
        [ known.Concept; known.Description ]
        |> List.map _.Trim().TrimEnd('.')
        |> List.filter (fun text -> text <> "" && text <> known.Name)
        |> List.map (fun text -> text + ".")

    let holds = if known.Holds.IsEmpty then "nothing of note" else String.Join(", ", known.Holds)

    [ yield $"""You are {String.Join(" ", (known.Name + ".") :: about)}"""
      yield $"Your attitude toward the party: {known.Attitude}."
      yield $"You have with you: {holds}."
      if not known.Wants.IsEmpty then
          yield $"""What you want: {String.Join("; ", known.Wants)}"""
      yield! known.Owes
      if not known.Seen.IsEmpty then
          yield ""
          yield "What you saw before:"
          yield! known.Seen |> List.map (fun line -> "- " + line)
      match known.Latest with
      | Some narration ->
          yield ""
          yield "What you saw last:"
          yield narration
      | None -> ()
      yield "" ]

let personQuestion (world: World) (view: View) (input: string) (favour: Asked.Favour) (order: string list) =
    let options = Map [ "YES", "you agree, for a fair price if you want one"; "NO", "you refuse" ]

    String.Join(
        "\n",
        [ yield! knownLines (known world view)
          yield $"The players now write (their side only): {input}"
          yield wanted world favour
          yield "Do you agree?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

// ---------- Only asking about a price (#490, docs/design/ask-first.md) ----------

let priceRule =
    "You help run a D&D storybook game. You read the last page of the story and what the player wrote next for the heroes, and say whether the heroes now make a deal, or only ask about a price."

let priceOrders = [ OnlyAsks.words; List.rev OnlyAsks.words ]

let priceQuestion (page: string) (input: string) (order: string list) =
    let options =
        Map
            [ "PAY",
              "the heroes deal: they buy, pay, sell, hire, order, tip or give coin, or they agree to a price, a trade or an offer, however short the words. So is asking for goods or a service as a customer who orders them. Asking the price and then taking it is PAY too, and so is a yes to a price named on the last page"
              "NOT",
              "the heroes only ask about a price or haggle: what something of the other person's costs, what terms they want, whether they would sell it or take less, or what they would give for a thing of the heroes'. Nothing is agreed yet"
              "OTHER",
              "neither: the heroes ask for work, for what a job pays, for a reward, a debt, a favour, a gift or a loan, or the words are about something else" ]

    [ "THE LAST PAGE:"
      page
      ""
      $"THE PLAYER WRITES: {input}"
      ""
      "What do the heroes do in these words?"
      yield! QuestionPrompts.optionLines options order
      QuestionPrompts.oneWord order ]
    |> String.concat "\n"

/// The Resolver's note when the words only ask.
let onlyAsksNote (world: World) (price: OnlyAsks.Price option) =
    match price with
    | None -> ""
    | Some price ->
        let who = price.Of |> Option.map (Slice.name world) |> Option.defaultValue "The person asked"

        $"\n\nTHE PARTY ONLY ASKS ABOUT A PRICE (a fact; the beat follows it):\n{who} names a price in gold, keeps to it, or comes down after a won roll, and then waits for the party's answer. The party has agreed to nothing yet: no coin is paid, and what the price is for stays where it is. A price named is no promise of a reward."

// ---------- A reward that stands ready (#582, docs/design/asked-and-paid.md) ----------

let claimRule =
    "You help run a D&D storybook game. The heroes have done a deed, and somebody here still owes them the reward for it. You read the last page of the story and what the player wrote next for the heroes, and say whether these words go for that reward."

let claimOrders = [ OwedReward.words; List.rev OwedReward.words ]

let claimQuestion (page: string) (input: string) (owed: OwedReward.Owed) (order: string list) =
    let giver = owed.Giver.Name
    let shown = owed.Shown |> List.map _.Name |> String.concat ", "

    let options =
        Map
            [ "CLAIM",
              $"the heroes say or show that the deed is done, hand over the proof or what was asked for, or ask for, collect or take what is owed: from {giver} or through anybody else, however indirect the words, and whatever else they do besides"
              "PUSH",
              "the heroes want more than was promised, or something besides it for the deed, or go for it with a lie, a threat or a trick"
              "OTHER",
              $"the words are about something else: another question, a talk, a purchase, a wound, a rest, a look around, a thing for somebody. Neither the deed nor the reward is what they are after, though {giver} may be spoken to or of" ]

    [ "THE LAST PAGE:"
      page
      ""
      $"THE REWARD: {giver} owes the heroes {Gold.words owed.Promise.Amount} for {owed.Promise.For}. They have with them: {shown}."
      ""
      $"THE PLAYER WRITES: {input}"
      ""
      "What do the heroes do in these words?"
      yield! QuestionPrompts.optionLines options order
      QuestionPrompts.oneWord order ]
    |> String.concat "\n"

/// The Resolver's note when the words are about something else.
let unclaimedNote (unclaimed: OwedReward.Owed option) =
    match unclaimed with
    | None -> ""
    | Some owed ->
        $"\n\nNOBODY ASKS FOR THE REWARD (a fact; the beat follows it):\nThe player's words are about something else. What {owed.Giver.Name} owes for {owed.Promise.For} waits until the party brings it up: on this page it is not paid, the quest does not end, and the beat and the summary do not tell of a payment."

// ---------- The Resolver's note (section 6) ----------

/// The answer as a fact at the end of the Resolver's request; empty when there is none, or when the player never named
/// the thing (`Asked.Ask.Named`), so the request is as before.
let resolverNote (world: World) (answer: Asked.Answer option) =
    match answer with
    | None
    | Some { Ask = { Named = false } } -> ""
    | Some answer ->
        let name = Slice.name world answer.Ask.Person

        let thing item = world.Items.TryFind item |> Option.map _.Name |> Option.defaultValue (Id.item item)

        let fact =
            match answer.Yes, answer.Ask.Favour with
            | true, Asked.Favour.Thing item ->
                $"{name} agrees to let the party have the {thing item}, for a fair price if they want one. Show it done, with the ops it needs."
            | true, Asked.Favour.Deed ->
                $"{name} agrees to do what the party asks, for a fair price if they want one. Show it done, with the ops it needs."
            | true, Asked.Favour.Reward ->
                $"{name} agrees to promise the party a fair reward. Show it, with the ops it needs."
            | false, Asked.Favour.Thing item -> $"{name} refuses. The {thing item} stays with them."
            | false, Asked.Favour.Deed -> $"{name} refuses to do what the party asks."
            | false, Asked.Favour.Reward -> $"{name} refuses to offer a reward."

        $"\n\nTHE PERSON ASKED HAS ANSWERED (a fact; the beat follows it):\n{fact}"
