/// The words of the person the party speaks to (#379, docs/design/people-answer.md). The Resolver writes them beside the
/// beat (`Resolution.Reply`); code checks them, joins them to the beat, and sees that they are on the page.
module RPGGen.Core.Replies

open System.Text.RegularExpressions

/// The Resolver's word for "the party speaks to none of them".
let nobody = "nobody"

/// One person's words, checked.
type Line = { Speaker: Character; Says: string }

/// The bare words, on one line, ending as speech does (`Speakers.quotes` tells speech from a word quoted for its own sake
/// by that).
let private bare (says: string) =
    let words = Regex.Replace(says, "[\"“”]", "")
    let words = Regex.Replace(words, @"\s+", " ").Trim()

    if words <> "" && System.Char.IsLetterOrDigit words[words.Length - 1] then words + "." else words

/// The DM's own lines, which nobody says aloud: secrets not yet earned, what people want, and the arc's beats to come,
/// roles and aims.
let private untold (world: World) =
    [ for secret in world.Notebook.Secrets do
          if not (Notebook.earned secret) then
              secret.Truth
      yield! world.Notebook.Agendas.Values
      match world.Arc with
      | Some arc ->
          for beat in arc.Beats do
              if beat.Reached.IsNone then
                  beat.What

          for entry in arc.Cast do
              entry.Role
              yield! Option.toList entry.Wants
      | None -> () ]

/// The run of words that counts as a copy.
let private copied = 5

let private runs (text: string) = Pacing.words text |> Array.windowed copied |> Set.ofArray

/// Why code drops a reply.
type Drop =
    | NoWords
    /// It names somebody or something the players do not know.
    | UnknownName
    /// It shares a run of words with one of the DM's own lines.
    | Copied

/// The reply as the page may tell it, or why not; None for nobody. `seen`: the players' view of the page without the
/// reply, so a name of the arc's that the beat tells may be said.
let check (world: World) (seen: PlayersView.Seen) (reply: Reply option) : Result<Line, Drop> option =
    reply
    |> Option.bind (fun reply ->
        let (ReplierId who) = reply.Who

        world.Characters.TryFind(CharacterId who)
        |> Option.map (fun speaker ->
            let says = bare reply.Says
            let said = runs says

            if says = "" then
                Error NoWords
            elif PlayersView.namesHidden seen says then
                Error UnknownName
            elif untold world |> List.exists (fun secret -> not (Set.intersect said (runs secret)).IsEmpty) then
                Error Copied
            else
                Ok { Speaker = speaker; Says = says }))

/// The beat with the line after it.
let toldAfter (line: Line option) (beat: string) =
    match line with
    | Some line -> $"{beat} {line.Speaker.Name} says: “{line.Says}”".Trim()
    | None -> beat

/// The share of the line's words that must be in the page's quotation marks: the storyteller may change one or two.
let private enough = 0.7

/// Is the line on the page, in quotation marks (whole, or cut in two by "he said")?
let isOnPage (narration: string) (line: Line) =
    let quoted =
        Speakers.quotations narration
        |> List.collect (Speakers.text narration >> Pacing.words >> Array.toList)
        |> Set.ofList

    let words = Pacing.words line.Says |> Array.distinct
    let there = words |> Array.filter quoted.Contains |> Array.length
    float there >= enough * float words.Length

/// The paragraph code adds when the storyteller left the line out.
let paragraph (line: Line) = $"\n\n{line.Speaker.Name} said, “{line.Says}”"
