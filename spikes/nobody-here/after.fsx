// The rules of docs/design/nobody-here.md on the saved turns outside a fight: contests that become a check, and spells at nobody
// before and after. No model.
//   dotnet fsi spikes/nobody-here/after.fsx <out.txt> [<stories folder>]
#load "read.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let words (text: string) = Cues.words text |> Set.filter (fun word -> word.Length > 3)

let rows =
    Read.turns (fsi.CommandLineArgs |> Array.tryItem 2)
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone)
    |> Seq.collect (fun turn ->
        let page = turn.Page
        let world = turn.Before
        let answer = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions
        let mine = answer |> List.filter (fun action -> List.contains action.Actor world.Party)
        let nextDoor = Combat.madeNextDoor turn.Earlier world |> List.map _.Id
        let place = $"{turn.Run} {turn.Story} p{page.Number}"

        [ for was, now in List.zip mine (NotHere.unopposed world nextDoor page.Input mine) do
              if was <> now then
                  match was.Kind with
                  | Contest(kind, opponent, _) when now.Kind.IsContest ->
                      $"SAME {kind} | {world.Characters[opponent].Name} {world.Characters[opponent].Life} | {page.Input.Replace('\n', ' ')} | {was.Intent} | {place}"
                  | Contest(kind, opponent, _) ->
                      let person = world.Characters[opponent]
                      let isParty = List.contains opponent world.Party
                      let like = Set.intersect (words person.Concept) (words (page.Input + " " + was.Intent))
                      let company = World.present world |> List.filter (fun one -> not (List.contains one.Id world.Party)) |> List.map _.Name
                      let kind' = if isParty then "PARTY" else "OUT"
                      $"{kind'} {kind} | {person.Name} | like {Set.toList like} | here %A{company} | {page.Input.Replace('\n', ' ')} | {was.Intent} | {place}"
                  | _ -> () ])
    |> Seq.toList

rows |> List.countBy (fun row -> row.Split(' ')[0]) |> List.iter (fun (kind, count) -> printfn $"{kind} {count}")
File.WriteAllLines(fsi.CommandLineArgs[1], rows)
