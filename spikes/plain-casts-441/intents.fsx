// #441: do an act's words ("intent", written before its kind) go with whether it is a cast? Reads the saved answers of
// #404's two rounds: spells the caster knows in that build only. No model.
//   dotnet fsi spikes/plain-casts-441/intents.fsx <folder of runs>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

/// Spells #404 added: at head the hero does not know them.
let added = set [ "entangle"; "heroism"; "speak-with-animals"; "goodberry" ]

/// How the cast question writes an act it made a cast (`CastChoice.settle`): the act's own words follow the colon.
let made = Regex @"^\w+ casts [A-Z][\w' ]*( on [^:]+)?: "

let answers =
    [ for folder in Directory.GetDirectories(fsi.CommandLineArgs[1], "20261224-*-404-*") do
          let file = Path.Combine(folder, "outcomes.jsonl")

          if File.Exists file then
              for line in File.ReadLines file do
                  use doc = JsonDocument.Parse line
                  let case = doc.RootElement.GetProperty "Case"
                  let text (name: string) = case.GetProperty(name).GetString() |> string

                  match (text "Label").Split ':', Json.deserialize<PlannedAction list> (doc.RootElement.GetProperty("Actions").GetRawText()) with
                  | [| "cast"; who; spell |], Ok actions when
                      (text "Input").Contains " cast" && not (folder.Contains "head" && added.Contains spell)
                      ->
                      let own = actions |> List.filter (fun action -> action.Actor = CharacterId who)

                      let cast =
                          own
                          |> List.tryFind (fun action ->
                              match action.Kind with
                              | Cast(SpellId key, _) -> key = spell
                              | _ -> false)

                      match cast |> Option.orElse (List.tryHead own) with
                      | None -> ()
                      | Some action ->
                          let isMade = cast.IsSome && made.IsMatch action.Intent
                          let words = if isMade then made.Replace(action.Intent, "") else action.Intent
                          let keeps = Regex.IsMatch(words, @"\bcast", RegexOptions.IgnoreCase) || (Spellcasting.namedSpells words).Contains spell

                          (if (text "Fixture").EndsWith "-fight" then "in a fight" else "outside"),
                          (if keeps then "names the cast" else "paraphrases it"),
                          (if isMade then "saved by the cast question"
                           elif cast.IsSome then "cast by the Interpreter"
                           else "lost"),
                          text "Input"
                  | _ -> () ]

for (where, words, step), group in answers |> List.groupBy (fun (where, words, step, _) -> where, words, step) |> List.sortBy fst do
    printfn "%-11s %-15s %-27s %4d answers, %2d lines" where words step group.Length (group |> List.distinctBy (fun (_, _, _, input) -> input) |> List.length)
