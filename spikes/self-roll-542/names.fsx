// Whom the arc made and the players' view still hides, though a page wrote their role in small letters ("the smugglers" for The Smugglers) (#542).
// HERE: they stand where the page plays, and nobody else here has that role. AWAY: they do not. Each secret once in a story, at the first such page. No model.
//   dotnet fsi spikes/self-roll-542/names.fsx [from]
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261217"

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.map (Saved.turns >> List.ofSeq)
    |> Seq.filter (List.isEmpty >> not)

let bare (name: string) = Regex.Replace(name, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase)

/// The role as a page writes it in small letters: the whole name after "the", with up to two describing words between.
let small (name: string) =
    Regex($@"\b[Tt]he\s+(?:[a-z-]+\s+){{0,2}}{Regex.Escape((bare name).ToLowerInvariant())}(?![A-Za-z0-9-])")

/// Wider: only the last word of a longer name ("the sentry" for The Silent Sentry), one of many too ("a smuggler").
let wider (name: string) =
    let last = ((bare name).ToLowerInvariant().Split ' ' |> Array.last)
    let one = if last.Length > 3 && last.EndsWith 's' then Regex.Escape(last.TrimEnd 's') + "s?" else Regex.Escape last
    Regex($@"(?<![A-Za-z0-9-]){one}(?![A-Za-z0-9-])")

let isRoleName (name: string) =
    let words = (bare name).Split ' '
    PlayersView.isRole (Array.last words) && not (Regex.IsMatch(name, "'s |s' | of | the "))

let excerpt (rule: Regex) (text: string) =
    let found = rule.Match text
    text.Substring(max 0 (found.Index - 90), min (text.Length - max 0 (found.Index - 90)) 220).Replace("\n", " ")

let mutable storyCount = 0
let mutable pageCount = 0
let mutable people = 0
let mutable roles = 0

for turns in stories do
    storyCount <- storyCount + 1
    pageCount <- pageCount + turns.Length
    let last = List.last turns
    let pages = last.Earlier @ [ last.Page ]
    let found = System.Collections.Generic.HashSet<string>()
    let secretNames = System.Collections.Generic.HashSet<string>()

    let steps =
        ((turns.Head.Earlier |> List.truncate 1 |> List.map (fun page -> page, turns.Head.Before))
         @ (turns |> List.map (fun turn -> turn.Page, turn.After)))

    for page, world in steps do
        let upTo = pages |> List.takeWhile (fun other -> other.Number <= page.Number)

        for entity in PlayersView.unrevealed upTo "" world do
            match entity with
            | EntityRef.Character id when world.Characters.ContainsKey id ->
                let person = world.Characters[id]
                if secretNames.Add person.Name && isRoleName person.Name then roles <- roles + 1

                for kind, rule in [ "WHOLE", small person.Name; "LAST", wider person.Name ] do
                    if isRoleName person.Name && not (found.Contains(kind + person.Name)) && rule.IsMatch page.Narration then
                        let isHere = person.Location = world.PartyLocation && person.Life = Alive && not (person.Tags.Contains "hidden")

                        let last (name: string) = ((bare name).ToLowerInvariant().Split ' ' |> Array.last).TrimEnd 's'

                        let isShared =
                            world.Characters.Values
                            |> Seq.exists (fun other ->
                                other.Id <> id && other.Location = world.PartyLocation && last other.Name = last person.Name)

                        found.Add(kind + person.Name) |> ignore
                        let words = (bare person.Name).Split(' ').Length
                        let where = if isHere && not isShared then "HERE" elif isHere then "SHARED" else "AWAY"
                        printfn $"{kind} {where} words {words} | {turns.Head.Run} {turns.Head.Story} p{page.Number} | {person.Name} | ...{excerpt rule page.Narration}"
            | _ -> ()

    people <- people + secretNames.Count

printfn $"{storyCount} stories, {pageCount} pages, {people} secret people, {roles} of them with a role for a name"
