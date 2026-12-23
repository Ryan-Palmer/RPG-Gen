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

/// The reply as the page may tell it; None for nobody, no words, words copied from the DM's own lines, or a name the
/// players do not know. `seen`: the players' view of the page without the reply, so a name the beat tells may be said.
let line (world: World) (seen: PlayersView.Seen) (reply: Reply option) : Line option =
    reply
    |> Option.bind (fun reply ->
        let (ReplierId who) = reply.Who

        world.Characters.TryFind(CharacterId who)
        |> Option.map (fun speaker ->
            { Speaker = speaker
              Says = bare reply.Says }))
    |> Option.filter (fun line ->
        let said = runs line.Says

        line.Says <> ""
        && not (PlayersView.namesHidden seen line.Says)
        && untold world |> List.forall (fun secret -> (Set.intersect said (runs secret)).IsEmpty))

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
