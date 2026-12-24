/// #449: how often each trigger for the question fires on story pages of builds that ask the person (#263).
///   dotnet fsi spikes/gift-ground-449/rate.fsx <out folder>
#load "../condition-sources-281/pages.fsx"
open System
open System.Collections.Generic
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Pages

let rows = HashSet<string>()
let wanted (name: string) = String.CompareOrdinal(name, "20261220") >= 0 && name.StartsWith "2026" && not (name.Contains "blind3" || name.Contains "-b3-")
let marks = [ "askedthing"; "askeddeed"; "askedreward"; "askedowed"; "personasked" ]
let gives = Regex(@"\b(hand(s|ed|ing)?|giv(es?|en|ing)|gave|offer(s|ed|ing)?|press(es|ed|ing)?|pass(es|ed)|slid(es)?|toss(es|ed)?|hold(s|ing)? out|held out|thrusts?|sells?|sold|accepts?|gift)\b", RegexOptions.IgnoreCase)
let turns =
    load wanted
    |> List.filter (fun turn -> turn.Page.Round.IsNone && turn.Page.Timings.ContainsKey "personasked" && rows.Add(turn.Scenario + turn.Page.Narration + turn.Page.Beat))
let fired mark (page: Page) = page.Timings.TryFind mark |> Option.exists (fun value -> value > 0.0)
let made (turn: Turn) =
    turn.Accepted |> List.filter (function CreateItem item -> (let (Destination at) = item.Destination in at = "here" || Some at = (let (LocationId here) = turn.Before.PartyLocation in Some here)) | _ -> false)
let report title turns =
    let count test = turns |> List.filter test |> List.length
    let asked (turn: Turn) = marks |> List.exists (fun mark -> fired mark turn.Page)
    let company (turn: Turn) = not (Asked.company turn.Before).IsEmpty
    let has (turn: Turn) = not (made turn).IsEmpty
    let say name test = let n = count test in printfn "  %-62s %5d  %.2f per 100" name n (100.0 * float n / float (List.length turns))
    printfn "%s: %d pages" title (List.length turns)
    say "somebody asked for something" asked
    say "a new thing made here" has
    say "asked, and a new thing made here" (fun turn -> asked turn && has turn)
    say "company, and a new thing made here" (fun turn -> company turn && has turn)
    say "company, a new thing here, and the plan has a giving word" (fun turn -> company turn && has turn && gives.IsMatch turn.Page.Beat)
    say "company, new thing here, giving word, a person's name in the plan" (fun turn ->
        company turn && has turn && gives.IsMatch turn.Page.Beat && Asked.company turn.Before |> List.exists (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) turn.Page.Beat))
report "all story runs" turns
report "talk runs" (turns |> List.filter _.Run.Contains("talk"))
report "dev runs" (turns |> List.filter _.Run.Contains("dev"))
