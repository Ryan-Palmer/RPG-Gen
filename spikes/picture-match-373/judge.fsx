// Gemma looks at drawn pages and says whether each matches its page (#373, #374, #375): the act, the place, the weather
// and light. `dotnet fsi judge.fsx <out.jsonl> <story folder>...`; a story folder's name starts with its scenario.
// `--inside` first: only that question, the one that agreed with the readers.
// LM Studio only, one call at a time. Wording and marks: docs/design/picture-match.md, fixed before the first run.
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let onlyInside = fsi.CommandLineArgs |> Array.contains "--inside"

let out, folders =
    match fsi.CommandLineArgs |> List.ofArray |> List.except [ "--inside" ] with
    | _ :: out :: (_ :: _ as folders) -> out, folders
    | _ -> failwith "judge.fsx <out.jsonl> <story folder>..."

/// O: under the open sky; C: under a roof or rock; E: either. One letter a page, from the words, before any drawing.
let sky =
    JsonSerializer.Deserialize<Map<string, string>>(
        File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "sky.json")),
        Json.options
    )

let partOfDay minutes =
    match minutes % 1440 / 60 with
    | 5
    | 6 -> "at dawn"
    | hour when hour >= 7 && hour < 17 -> "by day"
    | 17
    | 18
    | 19 -> "at dusk"
    | _ -> "at night"

/// A question's name, its text and its options, each with what it means.
type Asked =
    { Name: string
      Text: string
      Options: (string * string) list }

let questions (page: Page) (world: World) (letter: char) =
    let place =
        World.tryLocation world.PartyLocation world
        |> Option.map (fun place -> $"{place.Name}. {place.Description}")
        |> Option.defaultValue ""

    let story = $"The page of the book says: {page.Narration}\nThe place: {place}"

    let light =
        { Name = "light"
          Text =
            $"{story}\nThe page happens outdoors, {partOfDay (World.minutes world.Clock)}. The weather: {world.Weather}.\nDoes the picture show this weather and this time of day?"
          Options =
            [ "YES", "the sky, the light and the weather in the picture agree with the page"
              "NO", "the picture shows other weather, or another time of day" ] }

    let weather =
        { Name = "weather"
          Text = "What is the weather in this picture?"
          Options =
            [ "RAIN", "rain is falling"
              "FOG", "fog or thick mist hides what is far away"
              "SNOW", "snow is falling"
              "CLEAR", "the air is clear, with a bright or a cloudy sky" ] }

    [ { Name = "act"
        Text = $"{story}\nDoes the picture show what happens on this page?"
        Options =
          [ "YES", "somebody in the picture does what the page tells"
            "NO", "the people only stand, walk or look about, or they do something else" ] }
      { Name = "stand"
        Text = "What are the people in this picture doing?"
        Options =
          [ "ACT", "somebody is in the middle of an act, or sits, kneels, falls or lies"
            "STAND", "they only stand, walk or look about" ] }
      { Name = "place"
        Text = $"{story}\nDoes the picture show the place where this page happens?"
        Options =
          [ "YES", "the surroundings in the picture agree with the page"
            "NO", "the surroundings are another place, such as outdoors when the page is in a room" ] }
      { Name = "inside"
        Text = "Where are the people in this picture?"
        Options =
          [ "INSIDE", "in a room, a cave or a tunnel, with a roof or rock over them"
            "OUTSIDE", "under the open sky" ] }
      if letter = 'O' then
          light
          weather ]

let wording (asked: Asked) (options: (string * string) list) =
    let lines = options |> List.map (fun (word, meaning) -> $"{word}: {meaning}")
    let words = options |> List.map fst |> String.concat ", "
    String.concat "\n" (asked.Text :: lines @ [ $"Answer with one word: {words}." ])

let http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)
File.Delete out
let clock = Diagnostics.Stopwatch.StartNew()

for folder in folders do
    let story = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)
    let scenario = sky.Keys |> Seq.find (fun (name: string) -> story.StartsWith name)

    let pages =
        Store.load (Store.StoriesRoot(Path.GetDirectoryName(Path.GetFullPath folder))) story
        |> Result.defaultWith (fun error -> failwithf "%s: %A" story error)
        |> _.Pages

    for page in pages do
        let picture = Path.Combine(folder, "pages", $"{page.Number}.png")

        if File.Exists picture then
            let png = File.ReadAllBytes picture

            for asked in
                questions page (Illustrate.worldAt pages page.Number) (sky[scenario][page.Number])
                |> List.filter (fun asked -> not onlyInside || asked.Name = "inside") do
                let words = asked.Options |> List.map fst

                let orders =
                    [ asked.Options; List.rev asked.Options ]
                    |> List.map (fun options ->
                        Llm.firstWordOddsSeeing
                            http
                            Llm.defaults
                            "vision"
                            EvalPrompts.visionRule
                            [ png ]
                            (wording asked options)
                            words
                            CancellationToken.None
                        |> _.Result
                        |> fst
                        |> Result.defaultWith (fun error -> failwithf "%s p%d %s: %s" story page.Number asked.Name error))

                let share word =
                    orders
                    |> List.averageBy (fun odds ->
                        (odds |> Map.tryFind word |> Option.defaultValue 0.0) / (odds |> Map.toSeq |> Seq.sumBy snd))

                {| Folder = Path.GetFullPath(folder).Replace('\\', '/')
                   Story = story
                   Scenario = scenario
                   Page = page.Number
                   Sky = string (sky[scenario][page.Number])
                   Weather = (Illustrate.worldAt pages page.Number).Weather
                   Mass = orders |> List.map (Map.toSeq >> Seq.sumBy snd) |> List.min
                   Question = asked.Name
                   Shares = words |> List.map (fun word -> word, share word) |> Map.ofList |}
                |> fun line -> File.AppendAllText(out, JsonSerializer.Serialize(line, Json.options) + "\n")

    printfn "%s %.0f s" story clock.Elapsed.TotalSeconds
