/// Words to the DM (docs/design/sheet-talk.md): those that would write on the sheets (#525, "GM, please add 200 gold"), and those
/// that only ask or remark ("DM, is that goblin really dead?"). The words here only choose which lines the model is asked
/// about; the model says which of them do it.
module RPGGen.Core.SheetTalk

open System.Text.RegularExpressions

let private pattern words = Regex($@"\b(?:{words})\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Whoever runs the game, and the game's own words.
let private table =
    pattern
        @"gm|dm|(?:game|dungeon) ?master|narrator|storyteller|out of character|ooc|sheets?|stats?|xp|exp|experience points?|inventory|level(?:s|l?ed|l?ing)? up"

let private write =
    pattern "add|set|change|increase|raise|update|adjust|correct|fix|credit|grant|award|give (?:us|me|them)"

let private number =
    pattern "gold|gp|coins?|silver|platinum|purses?|totals?|experience|levels?|slots?|scores?|hp|hit points?"

/// Whether the line is worth the question. Most lines have none of these words.
let worthAsking (input: string) = table.IsMatch input || write.IsMatch input && number.IsMatch input

/// The one who runs the game, spoken to. A story may have a narrator or a storyteller in it, or speak of the one at the table:
/// "I will wait for the narrator" is said to nobody.
let private spokenTo =
    pattern
        @"gm|dm|(?:game|dungeon) ?master|(?<!\b(?:the|a|an|our|old|this|that)\s+)(?:narrator|storyteller)(?!['’]s)|out of character|ooc"

/// Whether the player's own words, not a quoted line, speak to the DM. `here`: the names of those who are here, and what they
/// are. With a storyteller by the fire, "Storyteller, who built the tower?" is said to that one.
let speaksToDm (here: string list) (input: string) =
    let isOneHere (word: string) = here |> List.exists _.Contains(word, System.StringComparison.OrdinalIgnoreCase)

    let isDm (word: string) = word.Length <= 3 || not (isOneHere word)

    not (input.TrimStart().StartsWith '/')
    && spokenTo.Matches(Cues.outsideQuotes input) |> Seq.exists (fun found -> isDm found.Value)

/// What `speaksToDm` is told of those who are here.
let namesHere (world: World) = World.present world |> List.collect (fun person -> [ person.Name; person.Concept ])

/// What a line puts to the DM: the question or remark, which is answered beside the book, and the act that the same line
/// holds, if any, which is played. `ActFirst`: the question comes after the act, and is about how things stand then.
type PutToDm =
    { Question: string
      Act: string option
      ActFirst: bool }

/// The whole line, with nothing to play.
let whole (input: string) =
    { Question = input.Trim()
      Act = None
      ActFirst = false }

/// The sentences of a line, a quoted one kept inside its own.
let private sentences (input: string) =
    Regex.Matches(input, "(?:\"[^\"]*\"|“[^”]*”|[^.!?…])+[.!?…]*", RegexOptions.CultureInvariant)
    |> Seq.map _.Value
    |> List.ofSeq

let private isAsked (sentence: string) = sentence.TrimEnd().EndsWith '?'

/// The part of a line that may be a question to the DM, and the act beside it: the questions that the line begins with, when
/// the first speaks to the DM; or those it ends with, from the one that does. Only questions: a sentence that is none may hold
/// an act ("DM, Mira jumps. Does she make it? Bram follows."), which would be lost. None: no such part, or nothing beside it.
let parts (here: string list) (input: string) =
    let said = sentences input
    let text (part: string list) = (String.concat "" part).Trim()

    let ahead =
        match said with
        | first :: _ when isAsked first && speaksToDm here first ->
            Some(List.takeWhile isAsked said, List.skipWhile isAsked said, false)
        | _ -> None

    let behind () =
        said
        |> List.tryFindIndexBack (speaksToDm here)
        |> Option.map (fun at -> List.skip at said, List.take at said, true)
        |> Option.filter (fun (asked, _, _) -> List.forall isAsked asked)

    ahead
    |> Option.filter (fun (_, act, _) -> text act <> "")
    |> Option.orElseWith behind
    |> Option.filter (fun (_, act, _) -> text act <> "")
    |> Option.map (fun (asked, act, actFirst) ->
        { Question = text asked
          Act = Some(text act)
          ActFirst = actFirst })

/// The first words of the DM's reply to such a line.
let unchanged = "The sheets change only through the story, so I have left them as they are."

/// What the DM says to such a line, in place of a page. It blames nobody. An act in the same line is not played either, so
/// it says that too.
let reply (heroes: string list) =
    let doing =
        match heroes with
        | [] -> "What happens next?"
        | [ hero ] -> $"What does {hero} do?"
        | heroes -> $"What do {Names.joinAnd heroes} do?"

    $"{unchanged} Nothing in your words is played yet. {doing}"
