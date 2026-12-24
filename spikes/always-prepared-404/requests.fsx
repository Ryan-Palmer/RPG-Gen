// #404: which Interpreter requests of the labelled and exploit sets a build makes. No model.
//   dotnet fsi --lib:<a build of RPGGen.Eval> spikes/always-prepared-404/requests.fsx <out.jsonl>
// Run it on the head build and on the new one, and compare the two files: the lines that differ are the only items whose request #404 changes.
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let sets = Directory.GetFiles("evals/labelled", "*.json") |> Seq.append (Directory.GetFiles("evals/exploits", "*.json")) |> Seq.sort

let text (entry: JsonElement) (names: string list) =
    names
    |> List.tryPick (fun name ->
        match entry.TryGetProperty name with
        | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() |> Option.ofObj
        | _ -> None)

let request fixture input =
    let world, pages =
        try
            Fixtures.world fixture, Fixtures.pages fixture
        with _ ->
            ExploitFixtures.world fixture, [ (ExploitFixtures.fixture fixture).Page ]

    let view = Interpret.view world pages

    match world.Combat with
    | Some fight ->
        let _, schema, prompt = Interpret.ordersRequest world fight view input
        $"{schema}\n{prompt}"
    | None ->
        let schema, prompt = Interpret.interpretRequest world view input
        $"{schema}\n{prompt}"

let lines =
    [ for path in sets do
          use doc = JsonDocument.Parse(File.ReadAllText path)

          match doc.RootElement.ValueKind with
          | JsonValueKind.Object ->
              match doc.RootElement.TryGetProperty "items" with
              | true, items when items.ValueKind = JsonValueKind.Array ->
                  for entry in items.EnumerateArray() do
                      match text entry [ "fixture"; "Fixture" ], text entry [ "input"; "Input" ] with
                      | Some fixture, Some input ->
                          let made =
                              try
                                  request fixture input
                              with error ->
                                  $"no request: {error.Message}"

                          JsonSerializer.Serialize
                              {| Set = Path.GetFileNameWithoutExtension path
                                 Fixture = fixture
                                 Input = input
                                 Request = made |}
                      | _ -> ()
              | _ -> ()
          | _ -> () ]

File.WriteAllLines(fsi.CommandLineArgs[1], lines)
printfn "%d requests, %d not made" lines.Length (lines |> List.filter _.Contains("no request:") |> List.length)
