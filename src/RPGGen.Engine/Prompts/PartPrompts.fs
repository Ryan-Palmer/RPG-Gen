/// The words for a dead one's part that goes to somebody else (#486, docs/design/lost-part.md sections 3 and 4).
module RPGGen.Engine.PartPrompts

open RPGGen.Core
open RPGGen.Core.LostPart

let words = [ "ONE"; "TWO"; "THREE"; "FOUR"; "FIVE"; "SIX" ]

let none = "NONE"

let rule =
    "You read the plan of a story. Somebody that one of its events needs is gone. You say who or what could show the event instead. You answer with one word."

let private kind (carrier: Carrier) =
    match carrier.Kind with
    | CastPerson -> "a person"
    | CastCreature -> "a creature"
    | CastPlace -> "a place"
    | CastThing -> "a thing"

let private isGone (gone: CastEntry) = if StoryArc.canAct gone.Kind then "is dead" else "is destroyed"

/// Which of `carriers`, in the order asked, one answer word each.
/// `noneFirst`: NONE stands before them.
let choiceQuestion (world: World) (beat: Beat) (gone: CastEntry) (carriers: Carrier list) (noneFirst: bool) =
    let nobody = $"{none}: none of these could honestly show it"

    String.concat
        "\n"
        [ yield $"THE EVENT AS PLANNED: {beat.What}"
          yield $"WHAT IT TELLS THE PLAYERS: {beat.Lead}"
          yield $"{gone.Name} {isGone gone}, so it cannot happen like that."
          yield ""
          yield $"Who or what could honestly show the players the same point, now that {gone.Name} {isGone gone}?"
          if noneFirst then
              yield nobody
          for word, carrier in List.zip (List.truncate carriers.Length words) carriers do
              match carrier.Kind with
              | CastPlace ->
                  yield $"{word}: something that is there to see at {carrier.Name}, with nobody. {carrier.Known}"
              | _ -> yield $"{word}: {carrier.Name}, {kind carrier}, at {siteName world carrier}. {carrier.Known}"
          if not noneFirst then
              yield nobody
          yield "" ]

/// The event written anew for the one chosen. It holds what the players may know and the old event, and no secret.
let writeUser (world: World) (pages: Page list) (beat: Beat) (gone: CastEntry) (carrier: Carrier) =
    let place = siteName world carrier

    let there =
        match carrier.Site with
        | Stands id -> placeLook pages id
        | Planned _ -> ""

    let line (name: string) (words: string) = if words.Trim() = "" then name else $"{name} {words.Trim()}"

    let who = $"{carrier.Name} ({kind carrier}){Slice.bracket carrier.Pronouns}"

    String.concat
        "\n"
        [ yield "THE LAST PAGES:"
          for page in pages |> List.rev |> List.truncate 2 |> List.rev do
              yield page.Narration
              yield ""
          yield "AN EVENT OF THE PLAN THAT HAS NOT HAPPENED:"
          yield $"What: {beat.What}"
          yield $"Lead: {beat.Lead}"
          yield $"{gone.Name} {isGone gone}, so it cannot happen like that."
          yield ""
          match carrier.Kind with
          | CastPlace -> yield "WHAT SHOWS IT NOW: something that is there to see, with nobody."
          | _ -> yield line $"WHO OR WHAT SHOWS IT NOW: {who}." carrier.Look
          yield line $"WHERE: {place}." there
          yield ""
          yield
              $"WRITE NOW: the same event again, so that the players learn the same point from it at {place} without {gone.Name}."
          yield
              (match carrier.Kind with
               | CastPlace ->
                   "What: one sentence, at most 200 characters. What is there to see that shows the point: a mark, a trace, a thing left behind. Name no living person or creature."
               | CastThing ->
                   $"What: one sentence, at most 200 characters, with the name {carrier.Name} in it. What the thing shows as it lies there."
               | _ ->
                   $"What: one sentence, at most 200 characters, with the name {carrier.Name} in it. What {carrier.Name} does or says there that shows the point.")
          yield
              "It is a situation that the party can come upon, one thing in one place. Never say what the party does, finds or decides, and do not name them."
          yield $"{gone.Name} does nothing in it. You may name {gone.Name} only as gone: a body, a grave, what is left."
          yield
              "Keep every fact of the old event that can still be so. Add no other secret, no other person and no reason that is not given here. What the last pages told stays true."
          yield $"Lead: one sentence, what the party learns that points them to it, with the name {place} in it." ]
