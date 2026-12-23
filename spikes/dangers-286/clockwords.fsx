// #286 part A, tuning only: wordings of the clock question on the tuning clocks, each in two option orders.
// Usage: dotnet fsi spikes/dangers-286/clockwords.fsx <out.tsv> [<variant>,...]   (needs Gemma; run it through gpu.sh)
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

type ClockItem =
    { Id: string; Name: string; Steps: string list; Place: string; PlaceText: string; LastPage: string; Foe: bool }

let clocks =
    match Json.deserialize<ClockItem list> (File.ReadAllText(Path.Combine(root, "evals", "dangers", "clocks-tune.json"))) with
    | Ok items -> items
    | Error error -> failwith error

let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults

let lines (options: (string * string) list) = options |> List.map (fun (word, text) -> $"{word}: {text}") |> String.concat "\n"
let ask question options = let words = options |> List.map fst |> String.concat ", " in $"{question}\n{lines options}\nAnswer with one word: {words}."
let intro = "You help run a D&D storybook game."
let all (c: ClockItem) = c.Steps |> List.mapi (fun i s -> $"{i + 1}. {s}") |> String.concat "\n"
let last (c: ClockItem) = List.last c.Steps

let three =
    [ "FOE", "a creature or people come at the party themselves, at this place"
      "HAZARD", "water, fire, magic, a collapse or a sign: nobody the party could fight"
      "ELSEWHERE", "people or creatures do something, but to others or in another place" ]

let yesNo yes no = [ "YES", yes; "NO", no ]

let variants: (string * string * (ClockItem -> string) * (string * string) list) list =
    [ "three-full", $"{intro} A plan or danger has run its whole course. Sort what its last step brings.",
      (fun c -> $"{c.Name}, all of it now happened:\n{all c}\nThe party is at {c.Place}: {c.PlaceText}\nThe last page: {c.LastPage}\nWhat does the last step bring?"), three
      "three-nopage", $"{intro} A plan or danger has run its whole course. Sort what its last step brings.",
      (fun c -> $"{c.Name}, all of it now happened:\n{all c}\nThe party is at {c.Place}: {c.PlaceText}\nThe last step: {last c}\nWhat does the last step bring?"), three
      "three-step", $"{intro} Sort one thing that happens in the story.",
      (fun c -> $"The party is at {c.Place}.\nThis happens: {last c}\nWhat is it?"), three
      "yes-step", $"{intro} Say whether one thing that happens is an attack by a creature or people on the party itself.",
      (fun c -> $"The party is at {c.Place}.\nPart of: {c.Name}\nThis happens: {last c}\nIs it a creature or people attacking or closing in on the party?"),
      yesNo "a creature or people attack or close in on whoever is at the party's place" "it is water, fire, magic, a collapse or a sign, or it happens to others or in another place"
      "arrive-step", $"{intro} Say whether one thing that happens brings a hostile creature or hostile people to the party.",
      (fun c -> $"The party is at {c.Place}.\nPart of: {c.Name}\nThis happens: {last c}\nDoes a creature or people that could be fought arrive, close in or attack where the party is?"),
      yesNo "a creature or people arrive, close in, attack or seize things where the party is" "it is water, fire, magic, a collapse or a sign, or it happens to others or in another place"
      "arrive-two", $"{intro} Say whether the last thing that happens brings a hostile creature or hostile people to the party.",
      (fun c -> $"The party is at {c.Place}.\nPart of: {c.Name}\nFirst: {(if c.Steps.Length > 1 then c.Steps[c.Steps.Length - 2] else c.Name)}\nThen: {last c}\nBy then, has a creature or people that could be fought arrived, closed in or attacked where the party is?"),
      yesNo "a creature or people have arrived, closed in or attacked where the party is" "it is water, fire, magic, a collapse or a sign, or it happens to others or in another place"
      "arrive-all", $"{intro} A plan or danger has run its whole course. Say whether it brings a hostile creature or hostile people to the party.",
      (fun c -> $"The party is at {c.Place}: {c.PlaceText}\n{c.Name}, all of it now happened:\n{all c}\nThe last step: {last c}\nHas a creature or people that could be fought now arrived, closed in or attacked where the party is?"),
      yesNo "a creature or people have arrived, closed in or attacked where the party is" "it is water, fire, magic, a collapse or a sign, or it happens to others or in another place"
      "three-arrive", $"{intro} A plan or danger has run its whole course. Sort what its last step brings.",
      (fun c -> $"{c.Name}, all of it now happened:\n{all c}\nThe party is at {c.Place}: {c.PlaceText}\nThe last step: {last c}\nWhat does the last step bring?"),
      [ "FOE", "a creature or people arrive, close in, attack or seize things where the party is"
        "HAZARD", "water, fire, magic, a collapse, a sound or a sign: nobody the party could fight"
        "ELSEWHERE", "people or creatures do something, but to others or in another place" ]
      "someone", $"{intro} Say who or what acts in one thing that happens.",
      (fun c -> $"Part of: {c.Name}\nThis happens: {last c}\nWho or what acts?"),
      [ "SOMEONE", "a creature, a person or a group that could be fought"; "SOMETHING", "water, weather, fire, magic, a building or a feeling" ]
      "target", $"{intro} Say who one thing that happens is done to.",
      (fun c -> $"The party is at {c.Place}: {c.PlaceText}\n{c.Name}, so far:\n{all c}\nWho is the last step done to?"),
      [ "PARTY", "the party, or whoever is at the party's place"; "OTHERS", "someone else, another place, or nobody" ] ]

let wanted = if fsi.CommandLineArgs.Length > 2 then fsi.CommandLineArgs[2].Split ',' |> Set.ofArray else variants |> List.map (fun (n, _, _, _) -> n) |> Set.ofList

let rows =
    [ for name, rule, question, options in variants do
          if wanted.Contains name then
              let words = options |> List.map fst

              for clock in clocks do
                  let odds =
                      [ for order in [ options; List.rev options ] ->
                            (Shared.askOdds engine "clockcheck" rule (ask (question clock) order) words CancellationToken.None).GetAwaiter().GetResult() |> fst ]

                  let share word = odds |> List.map (Option.bind (Map.tryFind word) >> Option.defaultValue 0.0)
                  name, clock, share words.Head ]

for name, group in rows |> List.groupBy (fun (name, _, _) -> name) do
    for threshold in [ 0.5; 0.8 ] do
        let said = group |> List.filter (fun (_, _, odds) -> odds |> List.forall (fun o -> o >= threshold))
        let right, wrong = said |> List.partition (fun (_, clock, _) -> clock.Foe)
        printfn "%-13s at %.1f  right %d/38  wrong %d/55  %s" name threshold right.Length wrong.Length (wrong |> List.truncate 20 |> List.map (fun (_, c, _) -> c.Id) |> String.concat " ")

File.WriteAllLines(fsi.CommandLineArgs[1], [ for name, clock, odds in rows -> String.Join("\t", name :: clock.Id :: string clock.Foe :: (odds |> List.map (fun o -> o.ToString "F3"))) ])
