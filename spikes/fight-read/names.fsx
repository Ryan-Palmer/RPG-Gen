// The saved lines in which a name in small letters names somebody who is there, by the rule of 31 December, and the bursts that it
// leaves a friend out of (docs/design/right-target.md). No model.
//   dotnet fsi spikes/fight-read/names.fsx <out.md>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

/// The rule before it: the whole name in any case, or a word of it with its capital.
let wasNamed (input: string) (name: string) =
    let isIn options (words: string) = Regex.IsMatch(input, Cues.boundedPattern @"\p{L}0-9" words, options)
    let whole = Regex.Replace(name, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase)
    let many (word: string) = [ word; word + "s"; word.TrimEnd 's' ]

    isIn RegexOptions.IgnoreCase whole
    || Cues.ownNamingWords name |> List.collect many |> List.exists (isIn RegexOptions.None)

let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> not (run.Contains("sheet", StringComparison.OrdinalIgnoreCase)))
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let named =
    [ for turn in turns do
          for person in World.present turn.Before do
              if
                  RightTarget.givesName turn.Page.Input person
                  && not (wasNamed turn.Page.Input person.Name)
              then
                  person.Name, turn.Page.Input.Replace("\n", " ") ]
    |> List.distinct

let bursts =
    [ for turn in turns do
          for action in turn.Page.Actions do
              match action.Kind with
              | Cast(spell, targets) when RightTarget.harms spell ->
                  match (RightTarget.settle turn.Before [] turn.Page.Input [ action ]).Head.Kind with
                  | Cast(_, left) when left <> targets -> $"%A{targets} -> %A{left}", turn.Page.Input.Replace("\n", " ")
                  | _ -> ()
              | _ -> () ]

printfn $"{turns.Length} turns; newly named: {named.Length}; bursts and spells with other targets: {bursts.Length}"

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ for name, input in named -> $"- NAME {name}: {input}"
      for change, input in bursts -> $"- BURST {change}: {input}" ]
)
