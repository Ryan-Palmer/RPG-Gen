/// #455, #450, offline: how often one question "where is it when the page ends?" would be asked, by trigger. No model.
///   dotnet fsi spikes/where-things-455/fires.fsx <since>
#load "../condition-sources-281/pages.fsx"

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Pages

let since = fsi.CommandLineArgs[1]
let puttingDown = Regex(@"\b(?:put\w*|set(?:s|ting)?|lay\w*|leav\w*|drop\w*|plac\w*|hid(?:e|es|ing)|bur(?:y|ies|ying)|prop\w*|lean\w*|stash\w*|discard\w*|abandon\w*|let(?:s|ting)? go|releas\w*|toss\w*|throw\w*|hurl\w*|fling\w*|hang\w*|wedg\w*|plant\w*|stick\w*|dump\w*|chuck\w*|slid\w*|stand\w*)\b", RegexOptions.IgnoreCase)
let taking = Regex(@"\b(?:pick\w*|tak(?:es?|ing)|grab\w*|pocket\w*|tuck\w*|stow\w*|gather\w*|collect\w*|retriev\w*|snatch\w*|scoop\w*|pull\w*|lift\w*|recover\w*|fetch\w*|keep\w*|seiz\w*)\b", RegexOptions.IgnoreCase)

let turns =
    load (fun name -> name.StartsWith "2026" && String.CompareOrdinal(name, since) >= 0 && not (name.Contains "blind3" || name.Contains "-b3-"))
    |> List.filter _.Page.Round.IsNone
    |> List.distinctBy (fun turn -> turn.Scenario, turn.Page.Narration, turn.Page.Beat)

let live (item: Item) = not (item.Tags.Contains "destroyed")
let touched (turn: Turn) id = turn.Page.Requested |> List.exists (function TransferItem(moved, _) | DestroyItem(moved, _) -> moved = id | _ -> false)
let said (turn: Turn) (verbs: Regex) item =
    turn.Page.Input :: (turn.Page.Actions |> List.map _.Intent)
    |> List.exists (fun text -> Regex.Split(text, @"[.;!?]|, while\b|\bwhile\b") |> Array.exists (fun part -> verbs.IsMatch part && Cues.namesThing part item))
let named (turn: Turn) item = Cues.namesThing turn.Page.Input item

let lying (turn: Turn) = turn.Before.Items.Values |> Seq.filter (fun item -> live item && item.Holder = InLocation turn.Before.PartyLocation && not (touched turn item.Id)) |> List.ofSeq
let held (turn: Turn) = turn.Before.Party |> List.collect (fun who -> World.itemsHeldBy who turn.Before) |> List.filter (fun item -> live item && not (touched turn item.Id))

let report name (chosen: Turn -> Item list) =
    let asked = turns |> List.map chosen |> List.filter (List.isEmpty >> not)
    printfn "%s: %d pages (%.1f of 100), %d things" name asked.Length (100.0 * float asked.Length / float turns.Length) (asked |> List.sumBy _.Length)

printfn "%d pages" turns.Length
report "lies here, line names it" (fun turn -> lying turn |> List.filter (named turn))
report "lies here, beside a taking word" (fun turn -> lying turn |> List.filter (said turn taking))
report "held, beside a word of putting down" (fun turn -> held turn |> List.filter (said turn puttingDown))
report "both (named here, or held and put down)" (fun turn -> (lying turn |> List.filter (named turn)) @ (held turn |> List.filter (said turn puttingDown)))
let noTry = turns |> List.filter (fun turn -> turn.Page.Actions |> List.forall _.Kind.IsImpossible)
printfn "pages where every act was refused: %d" noTry.Length
