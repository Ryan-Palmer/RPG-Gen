// #400: the blind set from its writer's lines (blind-lines.json, the brief is writer.md): the state of each line is built and
// `WonTries.offered` makes the offers, as play would (no model). Prints ids and counts only, never a line: the set must not
// be read by whoever words the question. Usage, after a build:
//   dotnet fsi spikes/won-tries-400/blind.fsx <a run with pages.jsonl> evals/won-tries/blind.json
#load "../refs.fsx"

open System.IO
open System.Text.Encodings.Web
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

type Line =
    { Id: string
      Actor: string
      Rolled: string
      Intent: string
      Foe: string
      Friends: string list
      Hurt: string list
      Weapons: string list
      Things: string list
      Labels: string list }

let run, out =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ run; out ] -> run, out
    | _ -> failwith "run, out"

let lines =
    match RPGGen.Engine.Json.deserialize<Line list>(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "blind-lines.json"))) with
    | Ok lines -> lines
    | Error error -> failwithf "%A" error

/// A saved story's world, for a hero to copy.
let saved =
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
    | Ok((_, _, pages) :: _) -> Evolve.fold Evolve.empty (Evolve.pageEvents pages.Head)
    | other -> failwithf "%A" other

let pattern = saved.Characters[saved.Party.Head]
let thing = saved.Items.Values |> Seq.head

let offers (line: Line) =
    let person hurt name =
        let max = pattern.Hp.Max

        CharacterId name,
        { pattern with
            Id = CharacterId name
            Name = name
            Life = Alive
            Conditions = Map.empty
            Hp = { pattern.Hp with Current = (if hurt then max - 1 else max) } }

    let heroes = line.Actor :: line.Friends

    let item kind name =
        ItemId name, { thing with Id = ItemId name; Name = name; Kind = kind; Holder = HeldBy(CharacterId line.Actor) }

    let world =
        { saved with
            Party = heroes |> List.map CharacterId
            Characters = heroes |> List.map (fun name -> person (List.contains name line.Hurt) name) |> Map.ofList
            Items =
                (line.Weapons |> List.map (item (Weapon "dagger"))) @ (line.Things |> List.map (item Gear))
                |> Map.ofList }

    let action =
        { Actor = CharacterId line.Actor
          Intent = line.Intent
          Kind = Check("", AbilityCheck Constitution, Difficulty.Easy, Normal, None) }

    WonTries.offered world (if line.Foe = "" then None else Some(CharacterId line.Foe)) action
    |> List.map WonTriesSet.nameOf

let items: WonTriesSet.Item list =
    lines
    |> List.map (fun line ->
        { Id = line.Id
          Actor = line.Actor
          Rolled = line.Rolled
          Intent = line.Intent
          Offers = offers line
          Labels = line.Labels })

let written = JsonSerializerOptions(WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping)
File.WriteAllText(out, JsonSerializer.Serialize(items, written).Replace("\r", "") + "\n")
printfn "%d lines" items.Length
WonTriesSet.problems items |> List.iter (printfn "%s")
