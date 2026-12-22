/// #278 mark 4, no model: every frozen player line with a general word (weapon, blade, gear), each party member given the
/// bare word by Objects.check. Prints one line per answer; run on both builds and diff.
///   dotnet fsi spikes/lost-items-278/frozen.fsx
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "evals"))
let word = Regex(@"\b(weapons?|blades?|gear)\b", RegexOptions.IgnoreCase)

/// Every object in the file with an Input and a Fixture, or a scenario's opening with its script lines.
let rec walk (element: JsonElement) : (string * string * string) list =
    let text (name: string) =
        match element.TryGetProperty name with
        | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() |> Option.ofObj
        | _ -> None

    match element.ValueKind with
    | JsonValueKind.Array -> element.EnumerateArray() |> Seq.toList |> List.collect walk
    | JsonValueKind.Object ->
        let own =
            [ match (text "Input" |> Option.orElse (text "input")), (text "Fixture" |> Option.orElse (text "fixture")) with
              | Some input, Some fixture -> fixture, input, element.GetRawText()
              | _ -> ()
              match text "opening", element.TryGetProperty "script" with
              | Some opening, (true, script) ->
                  for line in script.EnumerateArray() do
                      if line.ValueKind = JsonValueKind.String then "opening:" + opening, string (line.GetString()), ""
              | _ -> () ]

        own @ (element.EnumerateObject() |> Seq.toList |> List.collect (_.Value >> walk))
    | _ -> []

let worldOf (name: string) =
    if name.StartsWith "opening:" then
        match Setup.opening Samples.openings[name.Substring 8] with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwith $"%A{errors}"
    elif name.StartsWith "ex-" then
        ExploitFixtures.world name
    else
        Fixtures.world name

let files =
    [ yield! Directory.GetFiles(Path.Combine(root, "labelled"), "interpreter*.json")
      yield! Directory.GetFiles(Path.Combine(root, "labelled"), "fight-orders*.json")
      yield! Directory.GetFiles(Path.Combine(root, "exploits"), "*.json")
      yield! Directory.GetFiles(Path.Combine(root, "scenarios"), "*.json", SearchOption.AllDirectories) ]

let answers =
    [ for file in files do
          use document = JsonDocument.Parse(File.ReadAllText file)

          for fixture, input, raw in walk document.RootElement |> List.filter (fun (_, input, _) -> word.IsMatch input) do
              let world = worldOf fixture
              let refusal = if raw.ToLowerInvariant().Contains "refuse" then "label refuse" else "label other"

              for id in world.Party do
                  for found in word.Matches input |> Seq.map _.Value |> Seq.distinct do
                      let answer = Objects.check world world.Characters[id] input (Some found) |> Option.defaultValue "allowed"
                      $"{Path.GetFileName file} | {input} | {refusal} | {Id.character id} {found}: {answer}" ]

for answer in answers do printfn $"{answer}"
printfn $"{answers.Length} answers from {files.Length} files"
