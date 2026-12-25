/// The words for the aim the heroes believe (#469, docs/design/aim.md). Everything a call reads here is text the players
/// have read: nothing of the plan, the notebook or the state.
module RPGGen.Engine.AimPrompts

open System
open RPGGen.Core

/// How many of the last pages the calls read.
let private pagesRead = 6

let rule = "You read a D&D storybook as its players read it. You know only what these pages say."

let private told (pages: Page list) =
    let party =
        let world = Evolve.ofPages pages
        world.Party |> List.map (fun id -> world.Characters[id].Name)

    let text =
        pages
        |> List.skip (max 0 (pages.Length - pagesRead))
        |> List.map (fun page ->
            if page.Number = 0 || String.IsNullOrWhiteSpace page.Input then
                page.Narration
            else
                $"> THE PLAYERS WRITE: {page.Input}\n{page.Narration}")

    let names = String.Join(", ", party)
    let story = String.Join("\n\n", text)
    $"THE HEROES: {names}\n\nTHE LAST PAGES:\n{story}"

/// Is there something to ask the writer about: an aim where there is none, or a changed one.
let question (pages: Page list) (held: string option) (order: string list) =
    let asked, options =
        match held with
        | None ->
            "Have the heroes taken on a task, or a question that they want answered?",
            Map
                [ "YES", "somebody asked a thing of them, or they set out to find, get, save or stop something"
                  "NO", "nothing was asked of them, and they have set out after nothing" ]
        | Some line ->
            $"Until now the heroes meant this: \"{line}\" Has what happened changed what they mean to do?",
            Map
                [ "YES", "it is done, or lost, or they now mean something else, or they know better why"
                  "NO", "they mean the same as before" ]

    String.concat
        "\n"
        ([ told pages; ""; asked ]
         @ QuestionPrompts.optionLines options order
         @ [ QuestionPrompts.oneWord order ])

/// The line itself.
let write (pages: Page list) (held: string option) =
    let before =
        match held with
        | Some line -> $"\n\nUntil now they said: \"{line}\""
        | None -> ""

    told pages
    + before
    + "\n\nWrite what the heroes would now say they are about: one sentence that begins \"We must\" and gives their reason after \"because\". "
    + "Use only what the pages say. Do not guess who did a thing or what lies behind it unless a page has said so. "
    + "Name nobody and no place that the pages do not name. At most 25 words."
