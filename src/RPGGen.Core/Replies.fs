/// The words of the person the party speaks to (#379, docs/design/people-answer.md). The Resolver writes them beside the
/// beat (`Resolution.Reply`); code checks them, joins them to the beat, and sees that they are on the page.
module RPGGen.Core.Replies

open System.Text.RegularExpressions

/// The Resolver's word for "the party speaks to none of them".
let nobody = "nobody"

/// The first whole sentences of the words that are `most` words long at most. A longer first sentence stays whole up to
/// `longest` words; there are no words when it is longer still.
let shortened (most: int) (longest: int) (reply: Reply) =
    let sentences = Regex.Split(reply.Says.Trim(), @"(?<=[.!?…])\s+") |> Array.toList
    let length (text: string) = text.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Length

    let kept =
        [ 1 .. sentences.Length ]
        |> List.map (fun count -> sentences |> List.truncate count |> String.concat " ")
        |> List.filter (fun text -> length text <= most)
        |> List.tryLast
        |> Option.orElse (sentences |> List.tryHead |> Option.filter (fun text -> length text <= longest))

    { reply with
        Says = Option.defaultValue "" kept }

/// One person's words, checked.
type Line = { Speaker: Character; Says: string }

/// The bare words, on one line, ending as speech does (`Speakers.quotes` tells speech from a word quoted for its own sake
/// by that).
let private bare (says: string) =
    let words = Regex.Replace(says, "[\"“”]", "")
    let words = Regex.Replace(words, @"\s+", " ").Trim()

    if words <> "" && System.Char.IsLetterOrDigit words[words.Length - 1] then words + "." else words

/// The DM's own lines, which nobody says aloud: secrets not yet earned, agendas, who people are (a person's secret is often
/// in their `Concept`), and the beats to come, roles and aims of the arc and the side quests. Not the speaker's own aim: the
/// Resolver is asked to let them say what they want.
let private untold (world: World) (speaker: Character) =
    let beats =
        (world.Arc |> Option.map _.Beats |> Option.defaultValue []) @ (world.Sides |> List.collect _.Beats)

    let cast =
        (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)

    [ for secret in world.Notebook.Secrets do
          if not (Notebook.earned secret) then
              secret.Truth
      yield! world.Notebook.Agendas.Values
      // A job's place (#334): what is so there, and what the others there want.
      for place in world.Hooks |> List.choose _.Place do
          place.Really
          yield! place.Wants |> List.filter (fst >> (<>) speaker.Id) |> List.map snd
      for person in world.Characters.Values do
          if not (List.contains person.Id world.Party) then
              person.Concept
      for beat in beats do
          if beat.Reached.IsNone then
              beat.What
      for entry in cast do
          entry.Role

          if StoryArc.entityOf entry <> Some(Character speaker.Id) then
              yield! Option.toList entry.Wants ]

/// Why code drops a reply.
type Drop =
    | NoWords
    /// It names somebody or something the players do not know.
    | UnknownName
    /// It shares a run of words with one of the DM's own lines that the page does not tell already.
    | Copied
    /// Code changed the sum it speaks of (`Resolve.attempt`).
    | SumChanged

/// The reply as it was written; None for nobody.
let private written (world: World) (reply: Reply option) : Line option =
    reply
    |> Option.bind (fun reply ->
        let (ReplierId who) = reply.Who

        world.Characters.TryFind(CharacterId who)
        |> Option.map (fun speaker ->
            { Speaker = speaker
              Says = bare reply.Says }))

/// The reply as the page may tell it, or why not; None for nobody. `told`: the page's own words without the reply;
/// `seen`: the players' view of them, so a name of the arc's that the beat tells may be said; `won`: whom the party won over
/// on this page (#444), who may say what their own line holds.
let check
    (world: World)
    (seen: PlayersView.Seen)
    (won: Character list)
    (told: string)
    (reply: Reply option)
    : Result<Line, Drop> option =
    written world reply
    |> Option.map (fun line ->
        let runs = Copies.runs world

        /// Who the player's own people are, in the player's words (#331, #222), is no secret.
        let given = StoryArc.askedPeople world @ world.KeptPeople |> List.map (_.Role >> runs)

        /// Nor is a truth the party has earned (#507), though somebody's `Concept` or aim says the same.
        let earned = world.Notebook.Secrets |> List.filter Notebook.earned |> List.map (_.Truth >> runs)

        let opened =
            won |> List.filter (fun person -> person.Id = line.Speaker.Id) |> List.map (_.Concept >> runs)

        let own = Set.difference (runs line.Says) (Set.unionMany (runs told :: given @ earned @ opened))

        if line.Says = "" then
            Error NoWords
        elif PlayersView.namesHidden seen line.Says then
            Error UnknownName
        elif untold world line.Speaker |> List.exists (runs >> Set.intersect own >> Set.isEmpty >> not) then
            Error Copied
        else
            Ok line)

/// The share of the line's words that must be in the page's quotation marks: the storyteller may change one or two.
let private enough = 0.7

/// Are these words on the page, in quotation marks (whole, or cut in two by "he said")?
let areOnPage (narration: string) (says: string) =
    let quoted =
        Speakers.quotations narration
        |> List.collect (Speakers.text narration >> Pacing.words >> Array.toList)
        |> Set.ofList

    match Pacing.words says |> Array.distinct with
    // Only a price ("40."): figures are no words.
    | [||] ->
        let figures (text: string) = Regex.Matches(text, @"\d+") |> Seq.map _.Value |> Set.ofSeq

        let there =
            Speakers.quotations narration |> List.map (Speakers.text narration >> figures) |> Set.unionMany

        Set.isSubset (figures says) there
    | words ->
        let there = words |> Array.filter quoted.Contains |> Array.length
        float there >= enough * float words.Length

let isOnPage (narration: string) (line: Line) = areOnPage narration line.Says

/// Words in double quotation marks, or in single ones that no apostrophe makes.
let private spoken =
    Regex("""["“](?<says>[^"“”\n]+)["”]|(?<![\w'’])['‘](?<says>(?:[^'‘’\n]|(?<=\w)['’](?=\w))+)['’](?!\w)""")

let private saying =
    "(?:says|said|asks|asked|replies|replied|answers|answered|whispers|whispered|mutters|muttered|shouts|shouted|cries|cried|tells|told|calls|called|agrees|agreed|adds|added)"

/// Does the player give these words to one of the others: "says the barkeep" after them, or "Osbert says" before?
let private isOthers (others: string list) (input: string) (line: Match) =
    let who = @"(?:the|an?)\s+[\w'’-]+" :: (others |> List.map Regex.Escape) |> String.concat "|"

    Regex.IsMatch(
        input.Substring(line.Index + line.Length),
        $@"^[,.]?\s*{saying}\s+(?:{who})\b",
        RegexOptions.IgnoreCase
    )
    || Regex.IsMatch(input.Substring(0, line.Index), $@"\b(?:{who})\s+{saying}[,:]?\s*$", RegexOptions.IgnoreCase)

/// The lines that the player has the party say aloud (#658): what they wrote in quotation marks. Single marks must close
/// as speech does, since a word is quoted so for its own sake too. `others`: the names of whoever is not of the party;
/// what the player writes for them is only a wish.
let playersLines (others: string list) (input: string) : string list =
    spoken.Matches input
    |> Seq.filter (fun line -> "\"“".Contains line.Value[0] || ".,!?…".Contains line.Value[line.Value.Length - 2])
    |> Seq.filter (isOthers others input >> not)
    |> Seq.map (_.Groups["says"].Value.Trim())
    |> Seq.filter (fun says -> Pacing.words says <> [||])
    |> List.ofSeq

/// The paragraph code adds when the storyteller left the line out.
let paragraph (line: Line) = $"\n\n{line.Speaker.Name} said, “{line.Says}”"

/// The beat with the line after it, unless the beat quotes it already.
let toldAfter (line: Line option) (beat: string) =
    match line with
    | Some line when not (isOnPage beat line) -> $"{beat} {line.Speaker.Name} says: “{line.Says}”".Trim()
    | _ -> beat

/// The beat with the reply as it was written, for the questions code asks of an answer before the reply is checked.
let heard (world: World) (resolution: Resolution) =
    match written world resolution.Reply with
    | Some line when line.Says <> "" -> toldAfter (Some line) resolution.Beat
    | _ -> resolution.Beat

/// The things the answer moves or destroys that the reply speaks of by name ("I will keep that dagger"), for the checks of
/// a hero's thing nobody spoke of (`LetGo`, `BetweenHeroes`). Not the reply itself: their loose words ("everything", "all I
/// have") are common in talk.
let named (world: World) (resolution: Resolution) : string list =
    match resolution.Reply with
    | None -> []
    | Some reply ->
        resolution.Ops
        |> List.choose (function
            | TransferItem(id, _)
            | DestroyItem(id, _) -> world.Items.TryFind id
            | _ -> None)
        |> List.filter (Cues.namesThing reply.Says)
        |> List.map _.Name

let private anyNumber =
    Regex($@"\b{Text.number}\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// May the reply name a sum? Any number counts ("ninety crowns", "ninety for it"): it is asked only when code changed the sum.
let namesSum (says: string) = anyNumber.IsMatch says || not (Text.sums says).IsEmpty
