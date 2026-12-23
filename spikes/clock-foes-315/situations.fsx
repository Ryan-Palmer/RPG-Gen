// #315: the situations the plotter is asked for a clock in, and the request play would send. Loaded by draft.fsx.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

type Person = { Name: string; Concept: string; StatBlock: string; Attitude: Attitude }
type Turn = { Input: string; Narration: string; Summary: string }

/// A situation by a fresh author: a sample party in another world, and its first pages.
type Situation =
    { Id: string
      Title: string; Genre: string; Tone: string; Magic: string; Limits: string
      Party: string
      StartName: string; StartDescription: string; Weather: string; StartMinutes: int
      People: Person list
      Opening: string; OpeningSummary: string
      Turns: Turn list }

/// The page after which the plotter must write a clock, and what it lacks.
type Case = { Id: string; Pages: Page list; Wanted: Notebook.Needs; LastScene: string option }

let read<'t> (path: string) =
    match Json.deserialize<'t> (File.ReadAllText path) with
    | Ok value -> value
    | Error error -> failwith $"{path}: {error}"

let private blank number : Page =
    { Number = number; Input = ""; Actions = []; Rolls = []; Round = None; Defaulted = None; Requested = []
      Rejected = []; Repaired = false; Asides = None; ChapterTitle = None; Chronicle = None; Plotted = None
      Arced = None; Interpreted = None; Cast = None; FirstOps = None; FirstRejected = None; Events = []
      Beat = ""; Summary = ""; Narration = ""; Shot = None; ImagePrompt = None; Image = None; Audio = None; Timings = Map.empty }

let ofSituation (situation: Situation) : Case =
    let sample = Samples.openings[situation.Party]
    let spec: Setup.OpeningSpec =
        { sample with
            Bible = { sample.Bible with Title = situation.Title; Genre = situation.Genre; Tone = situation.Tone; Magic = situation.Magic; Limits = situation.Limits }
            StartName = situation.StartName
            StartDescription = situation.StartDescription
            StartVisual = situation.StartDescription
            Weather = situation.Weather
            StartMinutes = situation.StartMinutes }
    let events = match Setup.opening spec with Ok events -> events | Error errors -> failwith $"{situation.Id}: {errors}"
    let people: Op list =
        [ for person in situation.People ->
              CreateCharacter
                  { Name = person.Name; Concept = person.Concept; Visual = person.Concept; Description = person.Concept
                    StatBlock = Some person.StatBlock; Attitude = person.Attitude; Place = Place "here"; Carrying = [] } ]
    let first = { blank 0 with Events = events; Narration = situation.Opening; Beat = situation.Opening; Summary = situation.OpeningSummary }
    let opened = match Samples.withSetup people first with Ok page -> page | Error error -> failwith $"{situation.Id}: {error}"
    let turns =
        situation.Turns
        |> List.mapi (fun index turn -> { blank (index + 1) with Input = turn.Input; Narration = turn.Narration; Beat = turn.Narration; Summary = turn.Summary })
    { Id = situation.Id; Pages = opened :: turns; Wanted = { Scene = true; Secret = true; Clock = true }; LastScene = None }

/// The saved page after which a clock was drafted, as the plotter saw it: without what it then wrote.
let ofSaved (start: Runner.SavedStart) : Case =
    let pages =
        match Images.readSet (Path.Combine(RunsRoot.find Context.repoRoot start.Run, "pages.jsonl")) with
        | Ok set -> set |> List.pick (fun (name, seed, pages) -> if name = start.Scenario && seed = start.Seed then Some pages else None)
        | Error error -> failwith error
        |> List.filter (fun page -> page.Number <= start.Page)
    let last = List.last pages
    let earlier = List.truncate (pages.Length - 1) pages
    let before = if earlier.IsEmpty then DmNotebook.Empty else (Evolve.ofPages earlier).Notebook
    let now = last.Plotted.Value
    let fronts = (Evolve.ofPages pages).Arc |> Option.map (fun arc -> arc.Acts |> List.map _.Front.Name) |> Option.defaultValue []
    let held name = before.Clocks |> List.exists (fun clock -> clock.Name = name) || List.contains name fronts
    let known truth = before.Secrets |> List.exists (fun secret -> secret.Truth = truth)
    let arcSecrets = (Evolve.ofPages pages).Arc |> Option.map (fun arc -> arc.Beats |> List.map _.Lead) |> Option.defaultValue []
    let notebook =
        { now with
            Clocks = now.Clocks |> List.filter (fun clock -> held clock.Name)
            Secrets = now.Secrets |> List.filter (fun secret -> known secret.Truth || List.contains secret.Truth arcSecrets)
            Agendas = now.Agendas |> Map.filter (fun who _ -> now.Clocks |> List.exists (fun clock -> clock.Owner = Some who && held clock.Name))
            Scene = now.Scene |> Option.filter (fun scene -> scene.Began < start.Page) }
    let pages = earlier @ [ { last with Plotted = Some notebook } ]
    let closed = Notebook.closedQuestions pages notebook
    { Id = $"{start.Run.Substring(0, 15)}/{start.Scenario}-s{start.Seed}-p{start.Page}"
      Pages = pages
      Wanted = { Notebook.needs (World.parked (Evolve.ofPages pages)) notebook with Clock = true }
      LastScene = if notebook.Scene.IsNone then List.tryHead closed else None }

let load (set: string) : Case list =
    let file name = Path.Combine(root, "evals", "clocks", name)
    let saved name = read<Runner.SavedStart list> (file name) |> List.map ofSaved
    match set with
    | "tune" -> saved "tune-saved.json"
    | "blind" -> (read<Situation list> (file "blind-a.json") @ read<Situation list> (file "blind-b.json") |> List.map ofSituation) @ saved "blind-saved.json"
    | other -> failwith $"unknown set {other}"
