// #442, no model: saved commoners whose thing is named only by their description or concept, not by how they look.
//   bash spikes/harmless-clubs-429/build.sh <build> ../own-things-442/looks.fsx <runs> <since>
#load "../harmless-clubs-429/people.fsx"

open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "looks.fsx")) |> Array.tail

let named person = Arms.withLook person [] |> Option.map fst

let people =
    [ for folder in Directory.GetDirectories args[0] |> Array.sort do
          let run = Path.GetFileName folder

          if run >= args[1] then
              for story in People.readRun args[0] run do
                  for person in (Evolve.ofPages story.Pages).Characters.Values do
                      if person.StatBlock = Some "commoner" then
                          person ]
    |> List.distinctBy (fun person -> person.Name, person.Concept, person.Visual, person.Description)

let other =
    people
    |> List.filter (fun person -> (named { person with Description = ""; Concept = "" }).IsNone && (named person).IsSome)

printfn "%d people; %d with a thing from any field; %d only from the description or concept" people.Length (people |> List.filter (named >> Option.isSome) |> List.length) other.Length

for person in other do
    let from = if (named { person with Visual = ""; Concept = "" }).IsSome then "D" else "C"
    printfn "%s\t%s\t%s\tDESC %s\tCONCEPT %s" from (named person).Value person.Name person.Description person.Concept
