// #444's test: one real turn for each person and line, from a page 0 that the writer wrote.
//   dotnet fsi <folder>/play.fsx <head|won|hides> <people.jsonl> <first>-<last> <out.jsonl> [kinds]     (Gemma, through gpu.sh)
// Copy this file into a folder that holds the arm's build in `bin` and a `refs.fsx` that points to it.
// In `hides` the hidden thing is a notebook secret and the Concept is the surface role; else both are in the Concept.
#load "refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Person =
    { Id: string
      Opening: string
      Name: string
      Pronouns: Pronouns
      StatBlock: string
      Attitude: Attitude
      Role: string
      Hides: string
      Truth: string
      Visual: string
      Description: string
      Before: string
      Ask: string
      Other: string }

let arm, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[4]
let range = fsi.CommandLineArgs[3].Split '-' |> Array.map int
// Optional: only these kinds of page ("won,lost").
let kinds = if fsi.CommandLineArgs.Length > 5 then fsi.CommandLineArgs[5].Split ',' |> List.ofArray else []
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let ct = CancellationToken.None
let clock = Diagnostics.Stopwatch.StartNew()

let conceptOf (person: Person) =
    let they =
        match person.Pronouns with
        | Pronouns.She -> "she hides"
        | Pronouns.He -> "he hides"
        | _ -> "they hide"

    if arm = "hides" then person.Role else $"{person.Role}; {they} that {person.Hides}"

/// Page 0: the party at the opening's place with this person.
let pageOf (person: Person) =
    let scene =
        match person.Opening with
        | "compass" -> Samples.compass
        | "bell" -> Samples.drownedBell
        | _ -> Samples.greyhollow

    let opening: Page =
        { (ExploitFixtures.fixture "ex-mill").Page with
            Number = 0
            Events = Setup.opening scene |> Result.defaultWith (failwithf "%A")
            Summary = $"The party came to {scene.StartName} and met {person.Name}."
            Narration = person.Before }

    // Written as JSON, so that the script needs no build's own shape of the op.
    let op =
        Json.serialize
            [ {| CreateCharacter =
                  {| Name = person.Name
                     Pronouns = person.Pronouns
                     Concept = conceptOf person
                     Visual = person.Visual
                     Description = person.Description
                     StatBlock = person.StatBlock
                     Attitude = person.Attitude
                     Place = "here"
                     Carrying = List.empty<string> |} |} ]
        |> Json.deserialize<Op list>
        |> Result.defaultWith failwith

    let page = Samples.withSetup op opening |> Result.defaultWith failwith

    if arm = "hides" then
        let secret: Secret =
            { Truth = person.Truth
              Clues = []
              EarnedOn = None
              ToldOn = None }

        { page with
            Events = page.Events @ [ NotebookUpdated { DmNotebook.Empty with Secrets = [ secret ] } ] }
    else
        page

/// The seed whose first three dice on page 1 are all high (every asking roll is won) or all low (every one is lost). In the
/// first test the second die was the other way round, for contests; no page had one, and two heroes asking at once split.
let private seedFor (isWon: bool) (from: uint64) =
    Seq.initInfinite (fun step -> from + uint64 step)
    |> Seq.find (fun seed ->
        let rng = Rng.forPageMixed seed 1
        let faces = List.init 3 (fun _ -> rng.Next 20)
        if isWon then faces |> List.forall (fun face -> face >= 18) else faces |> List.forall (fun face -> face <= 3))

for line in File.ReadAllLines fsi.CommandLineArgs[2] do
    // The writer's fields begin with a small letter.
    let person =
        Text.RegularExpressions.Regex.Replace(line, "(?<=[{,]\\s*\")[a-z](?=[A-Za-z]*\"\\s*:)", _.Value.ToUpperInvariant())
        |> Json.deserialize<Person>
        |> Result.defaultWith failwith
    let number = int (person.Id.Substring 1)

    if number >= range[0] && number <= range[1] then
        let pages = [ pageOf person ]
        let from = uint64 number * 100000UL

        if out = "check" then
            let world = Evolve.ofPages pages
            let made = world.Characters.Values |> Seq.find (fun who -> who.Name = person.Name)
            let faces seed = let rng = Rng.forPageMixed seed 1 in List.init 3 (fun _ -> rng.Next 20)
            printfn $"{person.Id} {made.Concept} | {world.Notebook.Secrets.Length} | {pages.Head.Shot.IsSome} {pages.Head.Chronicle.IsSome} {pages.Head.Plotted.IsSome} | {faces (seedFor true from)} {faces (seedFor false from)}"

        for kind, input, seed in
            [ "won", person.Ask, seedFor true from
              "lost", person.Ask, seedFor false from
              "other", person.Other, from ]
            |> List.filter (fun (kind, _, _) -> out <> "check" && (kinds = [] || List.contains kind kinds)) do
            let header: StoryHeader =
                { LogVersion = 1
                  Id = $"{person.Id}-{kind}"
                  Title = "The Story"
                  Seed = seed
                  Created = DateTimeOffset.UnixEpoch
                  Parent = None
                  Style = None
                  Difficulty = None
                  Follows = None }

            let turned =
                try
                    (Pipeline.turn engine header pages input ignore ct).Result
                with error ->
                    Error(string error)

            let page, failed =
                match turned with
                | Ok page -> Some page, ""
                | Error error -> None, string error

            let lore =
                page
                |> Option.map (fun page ->
                    [ for event in page.Events do
                          match event with
                          | LoreAdded text -> text
                          | FactSet(key, value) -> $"{key}: {value}"
                          | _ -> () ])
                |> Option.defaultValue []

            File.AppendAllText(
                out,
                Json.serialize
                    {| Id = person.Id
                       Arm = arm
                       Kind = kind
                       Input = input
                       Lore = lore
                       Failed = failed
                       Before = person.Before
                       Page = page |}
                + "\n"
            )

        printfn $"{person.Id}: {clock.Elapsed.TotalMinutes:F1} minutes"
