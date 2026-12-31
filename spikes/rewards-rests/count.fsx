// How often the causes behind the wrong lines of #587 show on the saved turns. No model.
//   dotnet fsi spikes/rewards-rests/count.fsx <out.md>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let isSheet (run: string) = run.Contains("sheet", StringComparison.OrdinalIgnoreCase)
let has pattern (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

let hours =
    @"\b(?:(?:for|about|another|some|next)\s+)?(?:an|one|two|three|four|five|six|seven|eight|nine|ten|twelve|a few|a couple of|several|half an|half the|\d+)\s+(?:hours?|night)\b"

let rows =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fst >> isSheet >> not)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone)
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.map (fun turn ->
        let page, before, after = turn.Page, turn.Before, turn.After
        let voice = Cues.outsideQuotes page.Input
        let minutes = World.minutes after.Clock - World.minutes before.Clock
        let nameOf id = before.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)

        let owes who =
            Promises.opened before |> List.exists (fun promise -> promise.From = who)

        let against =
            page.Actions
            |> List.choose (fun action ->
                match action.Kind with
                | Contest(kind, who, _) when List.contains action.Actor before.Party -> Some(kind, who, action.Intent)
                | Check(_, kind, _, _, Some against) when List.contains action.Actor before.Party ->
                    Some(kind, CharacterId(Id.obstacle against), action.Intent)
                | _ -> None)

        let exits =
            before.Locations.TryFind before.PartyLocation
            |> Option.map (_.Exits >> List.map _.To)
            |> Option.defaultValue []

        let named =
            exits
            |> List.filter (fun id ->
                before.Locations.TryFind id
                |> Option.exists (fun place -> Cues.namesSomeone place.Name (Id.location id) voice))

        {| Place = $"{turn.Run} {turn.Story} p{page.Number}"
           Input = page.Input.Replace("\n", " ")
           Minutes = minutes
           Claim =
            against
            |> List.filter (fun (kind, who, _) -> owes who && kind = SkillCheck SleightOfHand)
            |> List.map (fun (_, _, intent) -> intent)
           AnyClaim = against |> List.exists (fun (_, who, _) -> owes who)
           Hours = has hours voice && has @"\b(?:sleep|rest|wait|nap|camp|watch|stay|doze|march|walk)" voice
           Haste =
            before.PartyLocation <> after.PartyLocation
            && has @"\b(?:hurr(?:y|ies)|as fast as|run all the way|make haste|quickly as|at a run|forced march)\b" voice
           Night = has @"\b(?:through|all)\s+(?:the\s+)?night\b" voice && has @"\b(?:walk|march|travel|go on|ride|press on)" voice
           Elsewhere =
            if
                before.PartyLocation <> after.PartyLocation
                && List.contains after.PartyLocation exits
                && not named.IsEmpty
                && not (List.contains after.PartyLocation named)
            then
                [ $"{named |> List.map nameOf} -> {nameOf after.PartyLocation}" ]
            else
                []
           TurnsRound = has @"\b(?:turn(?:s|ed)? (?:round|around|back)|and back again)\b" voice
           NotEnough =
            page.Beat.Contains "the gold is not enough"
            && Evolve.pageEvents page
               |> List.exists (function
                   | GoldChanged(who, gold) -> gold > 0 && List.contains who before.Party
                   | _ -> false)
           NotEnoughAll = page.Beat.Contains "the gold is not enough" |})
    |> Seq.toList

let lines =
    [ $"{rows.Length} turns outside a fight"
      for name, picked in
          [ "a nimble hand at somebody who owes the party", rows |> List.filter (_.Claim >> List.isEmpty >> not)
            "any roll against somebody who owes the party", rows |> List.filter _.AnyClaim
            "hours named with a rest, a wait or a walk", rows |> List.filter _.Hours
            "a walk in haste", rows |> List.filter _.Haste
            "a walk through the night", rows |> List.filter _.Night
            "moved another way than the one named", rows |> List.filter (_.Elsewhere >> List.isEmpty >> not)
            "of these, words that turn round", rows |> List.filter (fun row -> row.TurnsRound && not row.Elsewhere.IsEmpty)
            "turning round at all", rows |> List.filter _.TurnsRound
            "told that the gold is not enough", rows |> List.filter _.NotEnoughAll
            "of these, a hero gains coin", rows |> List.filter _.NotEnough ] do
          $"## {name}: {picked.Length}"

          for row in picked |> List.truncate 60 do
              $"- [{row.Minutes} min] {row.Claim} {row.Elsewhere} {row.Input} ({row.Place})" ]

lines |> List.filter (fun line -> not (line.StartsWith "-")) |> List.iter (printfn "%s")
File.WriteAllLines(fsi.CommandLineArgs[1], lines)
