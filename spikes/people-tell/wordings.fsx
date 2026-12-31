// Wordings for the question before the dice, in both orders.   (Gemma, through gpu.sh)
//   dotnet fsi spikes/people-tell/wordings.fsx <runs folder> <rows.jsonl> <odds.jsonl> [<rows.jsonl> <odds.jsonl>]
// The first set chooses the wording; the second set's odds are opened only for the wording that was chosen and committed.
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Row = { Id: string; Run: string; Story: string; Page: int; Person: string; Input: string; Intent: string }

let runs = fsi.CommandLineArgs[1]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let helps = "You help run a D&D 5e storybook game. "

let noReason =
    "To be frightened, hurt, sad, gruff, busy or a stranger is no such reason: people like that still say what they saw and know."

let reasons =
    "Such a reason is: they hide something that the answer would give away, it would harm them or their own, they are paid or sworn to be silent, or they are against the heroes."

let beyond = "Words that want more than an answer (a thing, a favour, leave to do something) or that threaten, trick or bargain are KEEP too."

type Wording =
    { Key: string
      Rule: string
      Ask: string -> string
      /// Each answer with its meaning; the first is the one that takes the roll away.
      Options: string -> (string * string) list }

let openOr keep name =
    [ "OPEN", $"{name} would tell it, or say that they do not know"
      "KEEP", keep name ]

let lives =
    "Who they are counts as well: somebody whose trade or whose side lives by silence keeps its matters to themself, and somebody who fled, stole or was sent may not say from what, what, or by whom."

let shown name =
    [ "NO", $"nothing here gives {name} a reason to hold it back, and the words only ask"
      "YES", "one of these is so" ]

/// The first round's a to d are in git (737b859a0); d is the one to beat.
let wordings =
    [ { Key = "e"
        Rule = $"{helps}A hero asks somebody something. {reasons} {lives} {noReason}"
        Ask = fun name -> $"Do the lines above give {name} a reason of their own to hold this answer back, or do the words want more than an answer?"
        Options = shown }
      { Key = "f"
        Rule = $"{helps}A hero asks somebody something. {reasons} {noReason}"
        Ask = fun name -> $"Do the lines above show, or does who {name} is suggest, a reason of their own to hold this answer back? Or do the words want more than an answer?"
        Options = shown }
      { Key = "g"
        Rule = $"{helps}A hero asks somebody something. {reasons} {noReason}"
        Ask = fun name -> $"By what the lines above say of {name}, would an honest answer to this cost them something?"
        Options =
          fun name ->
              [ "NO", $"nothing here says that {name} loses by it, and the words only ask"
                "YES", $"it would give away what {name} hides, harm them or their own, or help their enemies; or the words want more than an answer" ] } ]

let ask (rowsFile: string) (out: string) =
    let rows = File.ReadLines rowsFile |> Seq.map (Json.deserialize<Row> >> Result.defaultWith failwith) |> Seq.toList

    for run, ofRun in rows |> List.groupBy _.Run do
        let saved =
            File.ReadLines(Path.Combine(runs, run, "pages.jsonl"))
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.toList

        for row in ofRun do
            let before =
                saved
                |> List.filter (fun saved -> $"{saved.Scenario}-s{saved.Seed}" = row.Story && saved.Page.Number < row.Page)
                |> List.map _.Page
                |> List.sortBy _.Number

            let world = Evolve.ofPages before
            let person = world.Characters[CharacterId row.Person]
            let name = person.Name
            let lastPage = (List.last before).Narration.ReplaceLineEndings " "

            for wording in wordings do
                let options = wording.Options name
                let words = options |> List.map fst

                let odds =
                    [ words; List.rev words ]
                    |> List.map (fun order ->
                        let question =
                            String.Join(
                                "\n",
                                [ $"The last page: {lastPage}"
                                  ""
                                  $"{name}: {person.Concept}"
                                  $"{name} towards the heroes: {person.Attitude}"
                                  for want in NotebookPrompts.wantsOf world person do
                                      $"{name} wants: {want}"
                                  for truth in NotebookPrompts.hiddenOf world person do
                                      $"True, and the players do not know it: {truth}"
                                  ""
                                  $"The player writes: {row.Input}"
                                  $"What the hero does: {row.Intent}"
                                  wording.Ask name
                                  yield! QuestionPrompts.optionLines (Map options) order
                                  QuestionPrompts.oneWord order ]
                            )

                        (Shared.askSecretOdds engine "plaincheck" wording.Rule question words CancellationToken.None).Result
                        |> fst
                        |> Option.map (fun odds ->
                            let share word = odds |> Map.tryFind word |> Option.defaultValue 0.0
                            share words[0] / max 1e-9 (share words[0] + share words[1])))

                File.AppendAllText(out, Json.serialize {| Id = row.Id; Wording = wording.Key; Shares = odds |> List.map (Option.defaultValue 0.0) |} + "\n")

ask fsi.CommandLineArgs[2] fsi.CommandLineArgs[3]

if fsi.CommandLineArgs.Length > 5 then
    ask fsi.CommandLineArgs[4] fsi.CommandLineArgs[5]
