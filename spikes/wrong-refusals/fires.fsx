// Does play ask the lack question on the lines the check refuses (#456)? The saved turns again, through the real
// `Objects.checkAction`, with the thing's words as the copier writes them. No model.
//   dotnet fsi spikes/wrong-refusals/fires.fsx <runs folder> <first day>
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core

[ for story in Saved.stories fsi.CommandLineArgs[1] do
      if String.CompareOrdinal(fst story, fsi.CommandLineArgs[2]) >= 0 then
          for turn in Saved.turns story |> List.filter _.Page.Round.IsNone do
              for action in turn.Page.Actions do
                  match action.Kind, turn.Before.Characters.TryFind action.Actor with
                  | Impossible reason, Some actor when List.contains actor.Id turn.Before.Party && reason.StartsWith $"{actor.Name} has no " ->
                      let thing = reason.Substring(actor.Name.Length + " has no ".Length)
                      // The saved action's own kind is lost with the refusal: a plain act stands for it.
                      let act = { action with Kind = NoRoll "" }
                      for words in [ thing; $"her {thing}" ] do
                          match Objects.checkAction turn.Before actor turn.Page.Input act (Some words) with
                          | Some again -> (turn.Page.Input, actor.Name, reason), (words = thing, Objects.asksLack actor words again, again = reason)
                          | None -> ()
                  | _ -> () ]
|> List.distinct
|> List.countBy snd
|> List.iter (fun ((bare, asked, same), count) -> printfn $"words bare {bare}; asked {asked}; same reason {same}: {count} lines")
