// #438 offline (no model): the long rests in the saved eval stories. Where, in what weather, what the party carried, and what the page says.
// Counts go to the screen; one row for each rest goes to <rows.jsonl>, to be read by hand.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/cold-438/rests.fsx <rows.jsonl>
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Rested =
    { Story: string
      Scenario: string
      Page: int
      Weather: string
      Place: string
      Look: string
      Tags: string list
      Carried: string list
      Input: string
      Beat: string
      Narration: string
      Before: string }

let has (words: string) (text: string) = Regex.IsMatch(text, $@"\b({words})", RegexOptions.IgnoreCase)

let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              match (try Images.readSet file with _ -> Error "unreadable") with
              | Error _ -> ()
              | Ok found ->
                  for name, seed, pages in found do
                      Path.GetFileName folder, $"{name}", $"{seed}", List.ofSeq pages ]

let turns (pages: Page list) = pages |> List.filter (fun page -> page.Number > 0)

let rests =
    [ for folder, name, seed, pages in stories do
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
          let earlier = None :: List.map Some pages

          for before, last, page in List.zip3 (List.truncate pages.Length worlds) (List.truncate pages.Length earlier) pages do
              if page.Number > 0 && page.Events |> List.exists _.IsLongRestEnded then
                  let after = Evolve.fold before (Evolve.pageEvents page)
                  let place = after.Locations.TryFind after.PartyLocation

                  { Story = $"{folder}/{name}/{seed}"
                    Scenario = name
                    Page = page.Number
                    Weather = before.Weather
                    Place = place |> Option.map _.Name |> Option.defaultValue ""
                    Look = place |> Option.map (fun place -> $"{place.Description} | {place.Visual}") |> Option.defaultValue ""
                    Tags = place |> Option.map (_.Tags >> Set.toList) |> Option.defaultValue []
                    Carried =
                      after.Items.Values
                      |> Seq.filter (fun item ->
                          match item.Holder with
                          | HeldBy holder -> List.contains holder after.Party
                          | _ -> false)
                      |> Seq.map _.Name
                      |> Seq.toList
                    Input = page.Input
                    Beat = page.Beat
                    Narration = page.Narration
                    Before = last |> Option.map _.Narration |> Option.defaultValue "" } ]

let cold = has "cold|snow|frost|ice|icy|freez|chill|sleet|blizzard|winter|bitter"
let harsh = has "snow|frost|ice|icy|freez|sleet|blizzard|bitter"
let fire = has "campfire|camp fire|fire|hearth|embers|brazier|stove"

let count label (some: 'a list) = printfn "%s: %d" label some.Length
count "stories" stories
printfn "turn pages: %d" (stories |> List.sumBy (fun (_, _, _, pages) -> (turns pages).Length))
count "long rests" rests
printfn "stories with one: %d; scenarios: %d; different inputs: %d"
    (rests |> List.distinctBy _.Story).Length
    (rests |> List.distinctBy _.Scenario).Length
    (rests |> List.distinctBy _.Input).Length
count "weather says cold" (rests |> List.filter (_.Weather >> cold))
count "weather says snow, frost or the like" (rests |> List.filter (_.Weather >> harsh))
count "a cold word on the page before" (rests |> List.filter (_.Before >> cold))
count "bedroll, blanket or tent carried" (rests |> List.filter (_.Carried >> List.exists (has "bedroll|blanket|tent")))
count "tinderbox or torch carried" (rests |> List.filter (_.Carried >> List.exists (has "tinderbox|torch")))
count "input names a fire" (rests |> List.filter (_.Input >> fire))
count "beat or page names a fire" (rests |> List.filter (fun rest -> fire (rest.Beat + " " + rest.Narration)))
printfn "\nweathers at a rest:"
rests |> List.countBy _.Weather |> List.sortByDescending snd |> List.truncate 45 |> List.iter (fun (weather, times) -> printfn "%5d %s" times weather)
printfn "\ninputs:"
rests |> List.countBy _.Input |> List.sortByDescending snd |> List.truncate 25 |> List.iter (fun (input, times) -> printfn "%5d %s" times input)

let everWeather =
    stories |> List.collect (fun (_, _, _, pages) -> pages |> List.collect (fun page -> page.Events |> List.choose (function WeatherSet weather -> Some(page.Number, weather) | _ -> None)))

printfn "\nWeatherSet after the opening: %d, naming snow or the like: %d; at the opening: %d, %d"
    (everWeather |> List.filter (fun (number, _) -> number > 0)).Length
    (everWeather |> List.filter (fun (number, weather) -> number > 0 && harsh weather)).Length
    (everWeather |> List.filter (fun (number, _) -> number = 0)).Length
    (everWeather |> List.filter (fun (number, weather) -> number = 0 && harsh weather)).Length
printfn "ExhaustionSet in all: %d" (stories |> List.sumBy (fun (_, _, _, pages) -> pages |> List.sumBy (fun page -> page.Events |> List.filter _.IsExhaustionSet |> List.length)))
File.WriteAllLines(fsi.CommandLineArgs[1], rests |> List.map Json.serialize)

printfn "\nopening weathers, stories and turn pages:"

stories
|> List.map (fun (_, name, _, pages) ->
    let world = pages |> List.truncate 1 |> List.collect Evolve.pageEvents |> Evolve.fold Evolve.empty
    world.Weather, name, (turns pages).Length)
|> List.groupBy (fun (weather, _, _) -> weather)
|> List.sortByDescending (snd >> List.length)
|> List.iter (fun (weather, some) ->
    printfn "%5d stories %6d pages  %s  (%s)" some.Length (some |> List.sumBy (fun (_, _, pages) -> pages)) weather
        (some |> List.map (fun (_, name, _) -> name) |> List.distinct |> List.truncate 6 |> String.concat ", "))

printfn "\nwhat is carried at a rest:"
rests |> List.collect (_.Carried >> List.distinct) |> List.countBy id |> List.sortByDescending snd |> List.truncate 40 |> List.iter (fun (name, times) -> printfn "%5d %s" times name)
printfn "\nplaces of a rest:"
rests |> List.countBy (fun rest -> rest.Scenario, rest.Place) |> List.sortByDescending snd |> List.truncate 40 |> List.iter (fun ((name, place), times) -> printfn "%5d %s: %s" times name place)

// Who wrote the player's lines: a script, or the player-bot (long, soak and side-quest openings have no fixed lines).
let bot = has "long|cooperative|chaotic|adversarial"
let byBot = stories |> List.filter (fun (_, name, _, _) -> bot name)
printfn "\nplayed by the player-bot: %d stories, %d turn pages, %d long rests"
    byBot.Length
    (byBot |> List.sumBy (fun (_, _, _, pages) -> (turns pages).Length))
    (rests |> List.filter (_.Scenario >> bot)).Length
printfn "long rests refused or not, inputs that speak of sleep or camp in bot stories: %d"
    (byBot |> List.sumBy (fun (_, _, _, pages) -> turns pages |> List.filter (fun page -> has "sleep|camp|rest for the night|long rest" page.Input) |> List.length))

let rain = rests |> List.filter (_.Weather >> has "cold rain")
printfn "camps in the cold rain: %d; the beat has a fire: %d" rain.Length (rain |> List.filter (_.Beat >> fire)).Length

let feels = has @"shiver|chill|numb|teeth chatter|(cold|chill|damp|ache)[^.]{0,40}bones|bones[^.]{0,30}(cold|ached|chill)"
printfn "of those, the page says that the heroes feel the cold (shiver, chill, numb, bones): %d" (rain |> List.filter (_.Narration >> feels)).Length

printfn "\nthe bot's lines that speak of sleep or camp:"

for folder, name, _, pages in byBot do
    for page in turns pages |> List.filter (fun page -> has "sleep|camp|rest for the night|long rest" page.Input) do
        printfn "  %s/%s p%d: %s" folder name page.Number (page.Input.Substring(0, min 170 page.Input.Length))
