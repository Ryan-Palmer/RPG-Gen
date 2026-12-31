// Each enemy that a saved page made, met by four fighters' worth of room at Hard: who would be several? One line for each, to
// compare two builds. No model. dotnet fsi spikes/foes-read/single.fsx <folder of DLLs' output> <runs folder>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, root = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let runs =
    Directory.GetDirectories root
    |> Array.filter (fun run ->
        let name = Path.GetFileName run
        File.Exists(Path.Combine(run, "pages.jsonl")) && System.String.CompareOrdinal(name, "20261227") > 0
        && not (name.Contains "mechanics" || name.Contains "sheet"))

let hero = (Evolve.fold Evolve.empty (Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A"))).Characters[CharacterId "bram"]

let found =
    [ for run in runs do
          for text in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
              match Json.deserialize<Scorecard.SavedPage> text with
              | Error _ -> ()
              | Ok saved ->
                  for event in Evolve.pageEvents saved.Page do
                      match event with
                      | CharacterCreated foe when foe.Kind = NonPlayer && foe.Attitude = Hostile && saved.Page.Number > 0 ->
                          foe, saved.Page
                      | _ -> () ]
    |> List.distinctBy (fun (foe, page) -> foe.Name, page.Narration)

let lines =
    [ for foe, page in found do
          let ids = [ for n in [ "ana"; "bo"; "cy"; "di" ] -> CharacterId n ]
          let world =
              { Evolve.empty with
                  PartyLocation = foe.Location
                  Party = ids
                  Characters = Map.ofList ((foe.Id, foe) :: [ for id in ids -> id, { hero with Id = id; Name = Id.character id; Location = foe.Location } ]) }
          let band = Bands.gather (Some StoryDifficulty.Hard) 7UL (page.Number + 1) [ page ] "" world [ foe.Id ]
          let names = Evolve.fold world band |> fun after -> after.Bands |> List.collect World.bandMembers |> List.map (World.characterName after)
          $"""{foe.Name} | {foe.StatBlock} | {names |> String.concat ", "}""" ]

File.WriteAllLines(out, lines |> List.sort)
printfn "%d enemies in %d runs, %d several" found.Length runs.Length (lines |> List.filter (fun line -> not (line.EndsWith "| ")) |> List.length)
