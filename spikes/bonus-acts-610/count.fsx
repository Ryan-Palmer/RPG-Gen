// #610: how often a hero's words name a Bonus Action spell or feature beside another act, over all saved fight lines. No model.
// dotnet fsi spikes/bonus-acts-610/count.fsx <runs folder> <out.txt>. The output holds story text: never commit it.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let strikes = Regex(@"\b(?:attack\w*|str(?:ikes?|iking|uck)|swing\w*|stab\w*|slash\w*|shoot\w*|shot|fir(?:es?|ing)|loos(?:es?|ing)|lung(?:es?|ing)|thrust\w*|hack\w*|hits?|blasts?|cuts?|slams?|bash\w*|kicks?|punch\w*|eldritch blast|fights?)\b", RegexOptions.IgnoreCase)
let mark = Regex(@"\bmarks?\s+(?:the|that|my|his|her|its|our|a|him|it|her|them)\b", RegexOptions.IgnoreCase)
let onHit (spell: Spells.SpellData) = spell.Effect.IsOnHit
let bonusSpell key = Spells.tryFind key |> Option.filter (fun spell -> spell.CastingTime = Spells.BonusAction && not (onHit spell))
let rounds = [ for story in Saved.stories runs do for turn in Saved.turns story do if turn.Page.Round.IsSome then turn ] |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
let rows =
    [ for turn in rounds do
          let world = turn.Before
          let voice = Cues.outsideQuotes turn.Page.Input
          let named = Spellcasting.namedSpells voice
          let defaulted = turn.Page.Defaulted |> Option.defaultValue []
          for id in world.Party do
              match world.Characters.TryFind id with
              | Some hero when hero.Life = Alive ->
                  let own = turn.Page.Actions |> List.filter (fun act -> act.Actor = id && not (List.contains id defaulted))
                  let known = hero.Spells |> Option.defaultValue Set.empty
                  let spells =
                      Set.intersect known named |> Set.toList |> List.choose bonusSpell |> List.map _.Key
                      |> List.append (if known.Contains "hunters-mark" && mark.IsMatch voice then [ "hunters-mark" ] else []) |> List.distinct
                  let casts = own |> List.choose (fun act -> match act.Kind with Cast(spell, _) -> bonusSpell (Id.spell spell) |> Option.map _.Key | _ -> None)
                  let features = ClassFeatures.offered world turn.Page.Input [ id ] |> List.collect snd |> List.filter (fun entry -> entry.Timing = Features.BonusAction) |> List.map _.Key
                  let used = own |> List.choose (fun act -> ActionKinds.usableOf act.Kind |> Option.map _.Key)
                  let acts = own |> List.filter (fun act -> not (ActionKinds.isBonusFeature act.Kind))
                  let row why = why, $"{turn.Run} {turn.Story} p{turn.Page.Number} {hero.Name}", turn.Page.Input, own |> List.map (fun act -> $"%A{act.Kind}".Replace("\n", " ")) |> String.concat " + "
                  if not acts.IsEmpty then
                      for spell in spells do if not (List.contains spell casts) then row $"A spell beside an act: {spell}"
                  if not casts.IsEmpty then row (if strikes.IsMatch voice then "B cast, and a strike in the words" else "b cast alone")
                  for feature in features do if not (List.contains feature used) && not acts.IsEmpty then row $"C feature not used: {feature}"
                  if not used.IsEmpty then row (if acts.IsEmpty then (if strikes.IsMatch voice then "D feature alone, a strike in the words" else "d feature alone") else "e feature beside an act")
              | _ -> () ]
let text = rows |> List.groupBy (fun (why, _, _, _) -> why) |> List.sortBy fst
File.WriteAllLines(out, [ $"{rounds.Length} rounds"
                          for why, group in text do
                              $"== {why}: {group.Length}"
                              for _, where, input, acts in group |> List.distinctBy (fun (_, _, input, _) -> input) do $"  [{where}] {input} => {acts}" ])
printfn $"{rounds.Length} rounds"
for why, group in text do printfn $"{why}: {group.Length} ({group |> List.distinctBy (fun (_, _, input, _) -> input) |> List.length} lines)"
