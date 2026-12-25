// #513: every act that a saved plan gives to a hero whom the player's words name but who opens no clause of their own. No model.
//   dotnet fsi spikes/listener-acts-513/gather.fsx <out.jsonl>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Act =
    {
        Run: string
        Story: string
        Page: int
        Input: string
        Actor: string
        Others: string list
        Kind: string
        Intent: string
        /// The act is in the plan that was played, after every check.
        Played: bool
        Rolls: string list
        Plan: string list
        Beat: string
        Events: string list
        Text: string
    }

let kindOf (action: PlannedAction) =
    use document = JsonDocument.Parse(Json.serialize action.Kind)

    if document.RootElement.ValueKind = JsonValueKind.Object then
        (Seq.head (document.RootElement.EnumerateObject())).Name
    else
        document.RootElement.ToString()

/// The name opens a clause and no comma follows: "Bram climbs", "while Bram holds the rope"; not "Bram, look".
let opensClause (name: string) (voice: string) =
    Cues.namingWords name
    |> Seq.exists (fun word ->
        Regex.IsMatch(
            voice,
            $@"(?:^\s*|[.!?;]\s*|,\s*|\b(?:and|then|but|while|as|with)\s+){Regex.Escape word}\b(?!['’,])",
            RegexOptions.IgnoreCase
        ))

let runs = RunsRoot.folder (Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", "..")))

let stories =
    Directory.GetDirectories runs
    |> Array.sort
    |> Array.toList
    |> List.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> List.collect (fun folder ->
        match StoryJudge.readStories folder with
        | Error _ -> []
        | Ok stories -> stories |> List.map (fun story -> Path.GetFileName folder, story))

let pages =
    [ for run, story in stories do
          let worlds =
              story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

          for before, page in List.zip (List.truncate story.Pages.Length worlds) story.Pages do
              if page.Input <> "" && page.Round.IsNone && before.Combat.IsNone then
                  run, story, before, page ]

let acts =
    [ for run, story, before, page in pages do
          let voice = Cues.outsideQuotes page.Input
          let party = before.Party |> List.choose before.Characters.TryFind

          let planned = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions

          for action in planned do
              match party |> List.tryFind (fun hero -> hero.Id = action.Actor) with
              | Some hero when
                  Cues.namesSomeone hero.Name (Id.character hero.Id) page.Input && not (opensClause hero.Name voice)
                  ->
                  { Run = run
                    Story = $"{story.Scenario} {story.Seed}"
                    Page = page.Number
                    Input = page.Input
                    Actor = hero.Name
                    Others = party |> List.filter (fun other -> other.Id <> hero.Id) |> List.map _.Name
                    Kind = kindOf action
                    Intent = action.Intent
                    Played = page.Actions |> List.exists (fun played -> played.Actor = action.Actor)
                    Rolls = page.Rolls |> List.map Json.serialize |> List.filter _.Contains(Id.character hero.Id)
                    Plan =
                      planned
                      |> List.map (fun action -> $"{Id.character action.Actor} [{kindOf action}] {action.Intent}")
                    Beat = page.Beat
                    Events = page.Events |> List.map Json.serialize
                    Text = page.Narration }
              | _ -> () ]

File.WriteAllLines(fsi.CommandLineArgs[1], acts |> List.map Json.serialize)

printfn
    $"{stories.Length} stories, {pages.Length} pages outside a fight, {pages |> List.map (fun (_, _, _, page) -> page.Input) |> List.distinct |> List.length} lines"

printfn
    $"{acts.Length} acts on {acts |> List.distinctBy (fun act -> act.Run, act.Story, act.Page) |> List.length} pages, {acts |> List.distinctBy _.Input |> List.length} lines"
