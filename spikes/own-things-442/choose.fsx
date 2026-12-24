// #442, no model: what the app's own rule (`Arms.choose`) gives.
//   bash spikes/harmless-clubs-429/build.sh <build> ../own-things-442/choose.fsx saved <runs> <since> <out.tsv>   the people of saved runs, their old club left out
//   bash spikes/harmless-clubs-429/build.sh <build> ../own-things-442/choose.fsx people <people.tsv> <out.tsv>    a file of name, concept, look, carried
#load "../harmless-clubs-429/people.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "choose.fsx")) |> Array.tail

/// The thing's name, and where it came from: made for them (their look or work), theirs already, or bare hands.
let chosen (world: World) (person: Character) =
    match Arms.choose world person with
    | OwnThing.BareHands, _ -> "Bare Hands", "bare"
    | OwnThing.Thing _, Some made -> made.Name, "made"
    | OwnThing.Thing id, None -> world.Items[id].Name, "had"

match List.ofArray args with
| [ "saved"; runs; since; out ] ->
    let rows =
        [ for folder in Directory.GetDirectories runs |> Array.sort do
              let run = Path.GetFileName folder

              if run >= since then
                  for story in People.readRun runs run do
                      let world = Evolve.ofPages story.Pages

                      let clubless =
                          { world with
                              Items = world.Items |> Map.filter (fun _ item -> not (item.Name = "Club" && item.Description = "")) }

                      for person in world.Characters.Values do
                          if person.StatBlock = Some "commoner" then
                              let name, how = chosen clubless person
                              person.Name, person.Concept, $"{name}\t{how}\t{person.Name}\t{person.Concept}\t{person.Visual}" ]
        |> List.distinctBy (fun (name, concept, _) -> name, concept)
        |> List.map (fun (_, _, row) -> row)

    File.WriteAllLines(out, rows)
    printfn "%d people; %A" rows.Length (rows |> List.countBy (fun row -> (row.Split '\t')[1]))
| [ "people"; file; out ] ->
    let opening = Setup.opening Samples.compass |> Result.defaultWith (fun errors -> failwith $"%A{errors}")
    let world = Evolve.fold Evolve.empty opening

    let rows =
        [ for index, line in File.ReadAllLines file |> Array.filter ((<>) "") |> Array.indexed do
              let field = line.Split '\t'
              let carrying = field[3].Split(';', System.StringSplitOptions.TrimEntries ||| System.StringSplitOptions.RemoveEmptyEntries)

              let spec: NewCharacter =
                  { Name = field[0]; Concept = field[1]; Pronouns = Some Pronouns.They; Visual = field[2]; Description = ""
                    StatBlock = None; Attitude = Hostile; Place = Place "here"; Carrying = List.ofArray carrying }

              let made = Decide.newNpc world spec world.PartyLocation (CharacterId "somebody")
              let met = Evolve.fold world made
              let name, how = chosen met met.Characters[CharacterId "somebody"]
              $"{index + 1}\t{name}\t{how}\t{line}" ]

    File.WriteAllLines(out, rows)
    printfn "%d people; %A" rows.Length (rows |> List.countBy (fun row -> (row.Split '\t')[2]))
| _ -> printfn "see the top of this file"
