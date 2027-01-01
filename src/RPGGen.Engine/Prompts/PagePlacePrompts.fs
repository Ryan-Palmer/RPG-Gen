/// The question where a page leaves the party (docs/design/page-place-2.md): asked first in the plot step, in two orders, read by Core
/// PagePlace.
module RPGGen.Engine.PagePlacePrompts

open RPGGen.Core

let rule =
    "You read a story page and say where the heroes are when the page ends. Go by what the player wrote and what the pages tell. Answer with one letter."

/// `before`, `words` and `page`: the page before, what the player wrote, and the page that came of it. `placeName`: a place's name.
let question
    (heroes: string)
    (placeName: LocationId -> string)
    (here: LocationId)
    (before: string)
    (words: string)
    (page: string)
    (order: PagePlace.Where list)
    =
    let told where =
        match where with
        | PagePlace.At place when place = here -> $"at {placeName place}: they have not left it, or are back there"
        | PagePlace.At place -> $"at {placeName place}: the page has them there, or right at it"
        | PagePlace.Elsewhere -> "still on the way, or at some other place"
        | PagePlace.NotTogether -> "not all together: one is somewhere else"

    let listed =
        List.zip (PagePlace.letters order.Length) order
        |> List.map (fun (letter, where) -> $"{letter}: {told where}.")
        |> String.concat "\n"

    $"THE PAGE BEFORE:\n{before}\n\nTHE PLAYER WROTE:\n{words}\n\nTHE PAGE:\n{page}\n\nThe heroes are {heroes}. A place that they only see, speak of, plan to go to or send somebody to is not where they are.\nWhen THE PAGE ends, where are the heroes?\n{listed}\nAnswer with one letter."
