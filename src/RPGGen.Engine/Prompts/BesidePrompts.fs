/// The question where a person is when a page ends (#573, docs/design/log-behind.md): asked in the plot step in two orders,
/// read by Core Beside.
module RPGGen.Engine.BesidePrompts

open RPGGen.Core

let rule =
    "You read a story page and say where one person is when the page ends. Go only by what the pages tell. Answer with one letter."

/// `before` and `page`: the words of the page before and of the page.
let question (heroes: string) (name: string) (before: string) (page: string) (order: Beside.Where list) =
    let told where =
        match where with
        | Beside.Where.With ->
            $"{name} is with {heroes}, or right by them: at the same spot, where they can talk, touch or fight"
        | Beside.Where.Apart -> $"{name} is somewhere else: left behind, gone off, fled, or seen only from afar"
        | Beside.Where.Told ->
            $"nobody meets {name} on this page: they are only spoken of, thought of, heard of or remembered"

    let listed =
        List.zip Beside.letters order
        |> List.map (fun (letter, where) -> $"{letter}: {told where}.")
        |> String.concat "\n"

    $"THE PAGE BEFORE:\n{before}\n\nTHE PAGE:\n{page}\n\nThe heroes are {heroes}. When THE PAGE ends, where is {name}?\n{listed}\nAnswer A, B or C."
