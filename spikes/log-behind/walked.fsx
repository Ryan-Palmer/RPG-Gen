// docs/design/log-behind-2.md, rule W on fresh pages since 28 December, for a blind reader. No model.
//   dotnet fsi spikes/log-behind/walked.fsx <folder in .run>
// cases.md is for the reader; cases.tsv has the rule's side. Both hold story text: keep them in .run.
#load "../gold-books/pages.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Pages

let folder = fsi.CommandLineArgs |> Array.last
let flat (text: string) = (text.ReplaceLineEndings " ").Replace("\t", " ")
let has (pattern: string) (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

let seen = set [ "20261231-122153-danger-long-head"; "20261231-124831-deed-head" ]
let seenPart = [ "20261229-111026-play-29-unseen-bell-5"; "20261229-112732-play-29-unseen-compass-5"; "20261229-113640-play-29-greyhollow-1" ]

let going = @"(?:go|goes|head|heads|walk|walks|return|returns|follow|follows|travel|travels|set out|sets out|set off|sets off|run|runs|rush|rushes|move|moves|continue|continues|hurry|hurries|retreat|retreats|flee|flees|march|marches|race|races|dash|dashes|sprint|sprints|creep|creeps|sneak|sneaks|climb|climbs|descend|descends|make (?:our|their) way|step|steps|slip|slips|press on)"

let goesTo (world: World) (input: string) : LocationId list =
    let spoken = Regex.Replace(input, "\"[^\"]*\"|“[^”]*”", " ")
    let names = world.Locations.Values |> Seq.map (fun place -> place.Id, StoryArc.bareName place.Name) |> Seq.filter (fun (_, name) -> name.Length > 2) |> Seq.toList

    if input.StartsWith "/go " then
        let toward = input.Substring(4).Trim().TrimEnd '.' |> StoryArc.bareName
        names |> List.filter (fun (_, name) -> String.Equals(name, toward, StringComparison.OrdinalIgnoreCase)) |> List.map fst
    elif input.Contains '?' then
        []
    else
        let heroes = Harm.livingHeroes world |> List.map (fun hero -> Regex.Escape(hero.Name.Split(' ')[0]))
        let any = String.concat "|" heroes
        let each = $@"(?:{any})(?:(?:,| and|, and) (?:{any})){{{heroes.Length - 1}}}"

        [ for sentence in Regex.Split(spoken, @"(?<=[.!;])\s+") do
              for id, name in names do
                  let sentence =
                      names
                      |> List.filter (fun (_, other) -> other.Length > name.Length && other.Contains(name, StringComparison.OrdinalIgnoreCase))
                      |> List.fold (fun (text: string) (_, other) -> Regex.Replace(text, Regex.Escape other, "elsewhere", RegexOptions.IgnoreCase)) sentence

                  if has $@"\b(?:we|they|{each})\b[^.;]*?\b{going}\b[^.;]*?\b(?:to|toward|towards|into|for)\s+(?:the\s+)?{Regex.Escape name}(?!\w)(?!['’]s)" sentence then
                      id ]
        |> List.distinct

let cases =
    [ for turn in Pages.all do
          if turn.IsPlay && String.CompareOrdinal(turn.Run, "20261228") >= 0 && not (seen.Contains turn.Run) && not (List.contains turn.Run seenPart) then
              let world, page = turn.Before, turn.Page
              let isMade =
                  page.Events |> List.exists (fun event -> event.IsPartyMoved || event.IsFightBegan || event.IsLocationCreated)

              let isHeld = Harm.livingHeroes world |> List.exists (fun hero -> not (Sheet.canAct hero) || Sheet.held hero)

              if world.Combat.IsNone && page.Round.IsNone && not isMade && not isHeld && (Road.captors turn.Earlier).IsEmpty then
                  match goesTo world page.Input |> List.filter ((<>) world.PartyLocation) with
                  | [ place ] when Road.isNear turn.Earlier world place ->
                      let name = StoryArc.bareName (World.placeName world place)
                      let isMarked = page.Events |> List.exists (function TagSet(Location spot, _) -> spot = place | _ -> false)
                      let kind = if isMarked then "W1" elif page.Beat.Contains(name, StringComparison.OrdinalIgnoreCase) then "W2" else "W0"
                      let isToday =
                          [ PartyMove.walkFor turn.Earlier world page.Input; PartyMove.endsAt turn.Earlier world page.Input; PartyMove.goingFor turn.Earlier world page.Input ]
                          |> List.contains (Some place)
                      let lost = page.Rolls |> List.exists (function Checked(success = isWon) -> not isWon | _ -> false)
                      kind, isToday, lost, place, turn
                  | _ -> () ]
    |> List.distinctBy (fun (_, _, _, _, turn) -> turn.Page.Input, turn.Before.PartyLocation)

for key, group in cases |> List.countBy (fun (kind, isToday, lost, _, _) -> kind, isToday, lost) |> List.sort do printfn $"{key} {group}"

// In an order that tells nothing.
let mixed = cases |> List.sortBy (fun (_, _, _, _, turn) -> (turn.Page.Narration.Length * 7919 + turn.Page.Number) % 1009)

File.WriteAllLines(
    Path.Combine(folder, "cases.md"),
    [ for index, (_, _, _, _, turn) in List.indexed mixed do
          let world = turn.Before
          $"\n## C{index + 1:D3}"
          $"Heroes: " + (Harm.livingHeroes world |> List.map _.Name |> String.concat "; ")
          "Places of this story: " + (world.Locations.Values |> Seq.map _.Name |> String.concat "; ")
          for earlier in turn.Earlier |> List.rev |> List.truncate 2 |> List.rev do
              $"[page before] PLAYER: {earlier.Input}\n{earlier.Narration}"
          $"[THIS PAGE] PLAYER: {turn.Page.Input}\n{turn.Page.Narration}" ]
)

File.WriteAllLines(
    Path.Combine(folder, "cases.tsv"),
    [ for index, (kind, isToday, lost, place, turn) in List.indexed mixed do
          $"C{index + 1:D3}\t{kind}\t{isToday}\t{lost}\t{World.placeName turn.Before turn.Before.PartyLocation}\t{World.placeName turn.Before place}\t{turn.Run} {turn.Story} {turn.Page.Number}\t{flat turn.Page.Input}" ]
)
