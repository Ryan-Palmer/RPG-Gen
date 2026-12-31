// Is the advice of a refusal refused in its turn? Each command with a word that names nothing, in the last worlds of every saved
// story that is not blind: every name it then offers is typed instead. No model. dotnet fsi spikes/read-asides/advice.fsx [from]
#I "../../src/RPGGen.Eval/bin/Debug/net11.0"
#r "FSharp.SystemTextJson.dll"
#r "FsToolkit.ErrorHandling.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Line =
    { Scenario: string
      Seed: int
      Page: Page }

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261222"

let worlds =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun run ->
        not (run.Contains "blind")
        && String.CompareOrdinal(Path.GetFileName run, from) > 0
        && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Seq.collect (fun run ->
        File.ReadLines(Path.Combine(run, "pages.jsonl"))
        |> Seq.choose (fun line -> try Json.deserialize<Line> line |> Result.toOption with _ -> None)
        |> Seq.groupBy (fun line -> line.Scenario, line.Seed)
        |> Seq.collect (fun (_, lines) ->
            let pages = lines |> Seq.map _.Page |> Seq.toList
            // The whole story and its first half: a fight is often in the middle.
            [ pages; List.truncate (pages.Length / 2 + 1) pages ])
        |> Seq.choose (fun pages -> try Some(Evolve.ofPages pages) with _ -> None))

let offered (reason: string) =
    let after = Text.RegularExpressions.Regex.Match(reason, "you can (?:name|attack|ask|flee|go) (.+?)(?:, or write it.*|, or a thing to hand)?$")

    if after.Success then
        after.Groups[1].Value.Split([| ", "; " or "; " and " |], StringSplitOptions.RemoveEmptyEntries) |> Array.toList
    else
        []

let tries (world: World) =
    let mine =
        Commands.defaultActor world
        |> Option.bind (fun actor -> World.itemsHeldBy actor world |> List.tryHead)
        |> Option.map _.Name
        |> Option.defaultValue "sword"

    [ "/attack zzz", (fun name -> $"/attack {name}")
      "/recruit zzz", (fun name -> $"/recruit {name}")
      $"/give {mine} to zzz", (fun name -> $"/give {mine} to {name}")
      "/say zzz \"hello\"", (fun name -> $"/say {name} \"hello\"")
      "/go zzz", (fun name -> $"/go {name}")
      "/flee zzz", (fun name -> $"/flee {name}") ]

let found =
    [ for world in worlds do
          for first, again in tries world do
              match Commands.ofInput world first with
              | Some(Error reason) ->
                  for name in offered reason do
                      let said = again name

                      match Commands.ofInput world said with
                      | Some(Error refused) when not (refused.Contains "say which") -> first.Split(' ')[0], $"{said} -> {refused}", true
                      | _ -> first.Split(' ')[0], "", false

                  if world.Combat.IsSome && reason.Contains "/flee <exit>" && (Commands.exits world |> List.forall _.Tags.Contains("locked")) then
                      first, reason, true
              | _ -> () ]

for verb, all in found |> List.groupBy (fun (verb, _, _) -> verb) do
    let bad = all |> List.filter (fun (_, _, isBad) -> isBad)
    printfn "%s: %d offers followed, %d refused" verb all.Length bad.Length
    for _, line, _ in bad |> List.distinctBy (fun (_, line, _) -> line) |> List.truncate 6 do printfn "    %s" line
