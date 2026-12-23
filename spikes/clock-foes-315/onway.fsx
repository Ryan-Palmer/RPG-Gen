// #315, the other way: #286's question at the fill, reworded so that a foe on its way counts. On #286's 93 tuning
// clocks and its 40 gate clocks (both seen by now, so this chooses and never passes anything), each in two orders.
// Usage: dotnet fsi spikes/clock-foes-315/onway.fsx <out.tsv>   (needs Gemma; through gpu.sh)
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")
type ClockItem = { Id: string; Name: string; Steps: string list; Place: string; PlaceText: string; LastPage: string; Foe: bool }

let clocks set =
    match Json.deserialize<ClockItem list> (File.ReadAllText(Path.Combine(root, "evals", "dangers", $"clocks-{set}.json"))) with
    | Ok items -> items |> List.map (fun item -> set, item)
    | Error error -> failwith error

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let intro = "You help run a D&D storybook game."
let all (c: ClockItem) = c.Steps |> List.mapi (fun index step -> $"{index + 1}. {step}") |> String.concat "\n"
let lastTwo (c: ClockItem) = c.Steps |> List.skip (max 0 (c.Steps.Length - 2)) |> String.concat "\n"
let no = "it is water, fire, magic, a collapse or a sign, or it is done to others or in another place"

let variants: (string * string * (ClockItem -> string) * string) list =
    [ "coming-two", $"{intro} Say whether a hostile creature or hostile people are coming for the party.",
      (fun c -> $"The party is at {c.Place}.\nPart of: {c.Name}\nThis has happened:\n{lastTwo c}\nIs a creature or people that could be fought now coming for the party?"),
      "a creature or people are coming for the party: setting out, on the way, closing in or already here"
      "coming-all", $"{intro} A plan or danger has run its whole course. Say whether it sends a hostile creature or hostile people after the party.",
      (fun c -> $"The party is at {c.Place}: {c.PlaceText}\n{c.Name}, all of it now happened:\n{all c}\nIs a creature or people that could be fought now coming for the party?"),
      "a creature or people are coming for the party: setting out, on the way, closing in or already here"
      "meet-soon", $"{intro} A plan or danger has run its whole course. Say what the party meets next because of it.",
      (fun c -> $"The party is at {c.Place}: {c.PlaceText}\n{c.Name}, all of it now happened:\n{all c}\nWill the party soon have to face the creature or people behind this, where they are?"),
      "the creature or people behind this have the party, or their place, as their aim" ]

let rows =
    [ for name, rule, question, yes in variants do
          for set, clock in clocks "tune" @ clocks "gate" do
              let ask order =
                  let lines = order |> List.map (fun word -> word + ": " + (if word = "YES" then yes else no)) |> String.concat "\n"
                  let words = String.concat ", " order
                  $"{question clock}\n{lines}\nAnswer with one word: {words}."
              let odds =
                  [ for order in [ [ "YES"; "NO" ]; [ "NO"; "YES" ] ] ->
                        (Shared.askOdds engine "clockcheck" rule (ask order) order CancellationToken.None).GetAwaiter().GetResult() |> fst ]
              name, set, clock, odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue 0.0) ]

for (name, set), group in rows |> List.groupBy (fun (name, set, _, _) -> name, set) do
    let foes, others = group |> List.partition (fun (_, _, clock, _) -> clock.Foe)
    for threshold in [ 0.5; 0.8; 0.95 ] do
        let said = List.filter (fun (_, _, _, odds) -> odds |> List.forall (fun share -> share >= threshold))
        printfn "%-11s %-4s at %.2f  right %d/%d  wrong %d/%d" name set threshold (said foes).Length foes.Length (said others).Length others.Length

File.WriteAllLines(fsi.CommandLineArgs[1], [ for name, set, clock, odds in rows -> String.Join("\t", name :: set :: clock.Id :: string clock.Foe :: (odds |> List.map (fun share -> share.ToString "F3"))) ])
