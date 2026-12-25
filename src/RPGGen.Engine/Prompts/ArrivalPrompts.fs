/// An event told at its place by the page's own writers (#469, docs/design/event-next-page.md): the questions over a
/// finished page, the question over the player's words, and the Resolver's note.
module RPGGen.Engine.ArrivalPrompts

open System
open RPGGen.Core

let rule =
    "You read one page of a D&D storybook and what its players wrote. You know only what they say."

let private asked (lines: string list) (yes: string) (no: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no ]
    let answers = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)
    String.concat "\n" (lines @ answers @ [ $"Answer with one word: {words}." ])

/// Are the heroes at `place` as the page ends? Asked so that doubt is a no: a wrong no costs one page.
let thereQuestion (place: string) (input: string) (told: string) =
    asked
        [ $"The players wrote: {input}"
          $"The page:\n{told}"
          ""
          $"When this page ends, are the heroes at {place}?" ]
        "they are in it or right at it now"
        "they are on the way, have not set out, have left, or are somewhere else"

/// Does the page tell the event already?
let toldQuestion (what: string) (input: string) (told: string) =
    asked
        [ $"The players wrote: {input}"
          $"The page:\n{told}"
          ""
          $"Does this page already tell that this happens: {what}" ]
        "the page tells its main point"
        "it does not, or it only hints at it"

/// Do the player's words leave the event no room? Asked of the words alone, before the page is written.
let awayQuestion (place: string) (input: string) =
    asked
        [ $"The heroes are at {place}. The players now write: {input}"
          ""
          $"Do these words take the heroes away from {place}, or set them to fight, to flee or to sleep?" ]
        "they leave, set out for somewhere else, fight, flee or sleep"
        "the heroes stay where they are and do something there"

/// The Resolver's note on a page that tells the event. `lead`: the place of another waiting event.
let resolverNote (place: string) (what: string) (lead: string option) =
    String.concat
        "\n"
        [ yield "\n\nWHAT HAPPENS HERE NOW (your own plan, hidden from the players until this page tells it):"
          yield what
          yield
              $"In the beat, first what the party did; then this, plainly, in front of them at {place}. Do not bring in anew a person or thing that is here already, and move nobody who is held or elsewhere. Stop there. The party answers on the next page: do not say what they think, say, do or decide about it."
          match lead with
          | Some other ->
              yield
                  $"Something said, carried or left there points on to {other}: show what it is, and name {other} in the beat."
          | None -> () ]

/// The Narrator's note when a person's words and an event share a page: the words come first, then the event.
let orderNote (line: Replies.Line option) (events: Event list) =
    match line with
    | Some line when events |> List.exists _.IsBeatGiven ->
        $"\n\nWhat {line.Speaker.Name} says comes before the new thing that happens: first the answer, then the event, at the end."
    | _ -> ""
