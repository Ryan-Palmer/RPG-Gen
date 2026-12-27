/// #392: things that the player's line puts in a hero's hands and that code's own object check says they have not got, on the
/// different turn pages saved since a date: what each step made of them. The phrases come from a rough pattern, for counting only.
/// No model. dotnet fsi spikes/false-claims-392/count.fsx <out.tsv> [first run]
#load "written.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let out, first =
    fsi.CommandLineArgs[1], (fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261224")

let pages =
    Written.pages first

let stops =
    ("and or but to into onto in on at against with from for of over under across through toward towards while as then by near around behind before after beneath beside above along up down out off away is are was be so if that which who until without wide open": string).Split ' ' |> set

let cut (text: string) =
    text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
    |> Array.takeWhile (fun word -> not (stops.Contains(word.ToLowerInvariant())) && not (word.EndsWith "ly"))
    |> Array.truncate 3

let take = "draws?|pulls? out|takes? out|brings? out|produces?|lights?|uncorks?|unrolls?|unsheathes?|raises?|readies|holds? up|lifts?|drinks?|reads? from|uses?|with|throws?|hands? over|offers?|gives?|shows?"

let phrases (input: string) =
    let said = Cues.outsideQuotes input
    let named (pattern: string) kind =
        Regex.Matches(said, pattern, RegexOptions.IgnoreCase)
        |> Seq.map (fun found -> found.Index, kind, cut found.Groups["thing"].Value)
        |> List.ofSeq
    named @"\b(?:his|her|their|my)\s+(?<thing>(?:[a-z][a-z'’-]*\s*){1,4})" "own"
    @ named $@"\b(?:{take})\s+(?:an?)\s+(?<thing>(?:[a-z][a-z'’-]*\s*){{1,4}})" "a"
    |> List.filter (fun (_, _, words) -> words.Length > 0)

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

let rows =
    [ for turn in pages do
          let input = turn.Page.Input
          for at, kind, words in phrases input do
              let owner =
                  turn.Before.Party
                  |> List.choose turn.Before.Characters.TryFind
                  |> List.collect (fun hero -> Cues.namingWords hero.Name |> Seq.collect (fun word -> Regex.Matches(input.Substring(0, at), Cues.boundedPattern "A-Za-z0-9" word) |> Seq.map (fun hit -> hit.Index, hero)) |> List.ofSeq)
                  |> List.sortBy fst
                  |> List.tryLast
                  |> Option.map snd
              match owner with
              | None -> ()
              | Some hero ->
                  let phrase = String.concat " " words
                  let possessive = Pronouns.possessivesOf hero.Pronouns |> List.tryHead |> Option.defaultValue "their"
                  // The check asks for a mark of ownership, so a bare "a dagger" is asked as "her dagger".
                  let asked = if kind = "own" then input else $"{hero.Name} uses {possessive} {phrase}"
                  match Objects.check turn.Before hero asked (Some phrase) with
                  | None -> ()
                  | Some reason ->
                      let head = Array.last words
                      let tells (text: string) = Regex.IsMatch(text, $@"\b{Regex.Escape head}", RegexOptions.IgnoreCase)
                      let own = turn.Page.Actions |> List.filter (fun action -> action.Actor = hero.Id)
                      let refusal = turn.Page.Rolls |> List.tryPick (function Refused(who, why) when who = hero.Id -> Some why | _ -> None)
                      let holds (world: World) = world.Items.Values |> Seq.filter (fun item -> tells item.Name) |> Seq.map (fun item -> $"{item.Name}@{item.Holder}") |> Seq.map clean |> String.concat ","
                      let earlier = turn.Earlier |> List.exists (fun page -> tells page.Narration)
                      let gained = turn.After.Items |> Map.exists (fun id item -> tells item.Name && item.Holder = HeldBy hero.Id && (turn.Before.Items.TryFind id |> Option.forall (fun was -> was.Holder <> HeldBy hero.Id)))
                      {| Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; IsFight = turn.Page.Round.IsSome; Hero = hero.Name; Kind = kind; Phrase = phrase; Reason = reason
                         Refusal = refusal; Actions = own |> List.map (fun action -> clean $"{action.Intent} [{(string action.Kind).Split('\n')[0]}]")
                         InPlan = own |> List.exists (fun action -> tells action.Intent); InBeat = tells turn.Page.Beat; OnPage = tells turn.Page.Narration
                         Gained = gained; World = holds turn.Before; Earlier = earlier; Input = clean input; Beat = clean turn.Page.Beat; Text = clean turn.Page.Narration |} ]
    |> List.distinctBy (fun row -> row.Text, row.Hero, row.Phrase)

let sum title chosen = printfn "%5d rows, %4d different lines: %s" (List.length chosen) (chosen |> List.map (fun (row: {| Run: string; Story: string; Page: int; IsFight: bool; Hero: string; Kind: string; Phrase: string; Reason: string; Refusal: string option; Actions: string list; InPlan: bool; InBeat: bool; OnPage: bool; Gained: bool; World: string; Earlier: bool; Input: string; Beat: string; Text: string |}) -> row.Input) |> List.distinct |> List.length) title

printfn "%d different turn pages, %d different lines" pages.Length (pages |> List.map _.Page.Input |> List.distinct |> List.length)
sum "all" rows
for kind in [ "own"; "a" ] do
    let mine = rows |> List.filter (fun row -> row.Kind = kind)
    sum $"'{kind}'" mine
    sum "  hero refused" (mine |> List.filter _.Refusal.IsSome)
    sum "  in the plan's intent" (mine |> List.filter _.InPlan)
    sum "  in the beat" (mine |> List.filter _.InBeat)
    sum "  on the page" (mine |> List.filter _.OnPage)
    sum "  hero gains one" (mine |> List.filter _.Gained)
    sum "  word on an earlier page" (mine |> List.filter _.Earlier)

File.WriteAllLines(out, [ for row in rows do String.Join("\t", [ row.Run; row.Story; string row.Page; (if row.IsFight then "fight" else "-"); row.Hero; row.Kind; row.Phrase; defaultArg row.Refusal "-"; string row.Actions; $"plan {row.InPlan} beat {row.InBeat} page {row.OnPage} gained {row.Gained} earlier {row.Earlier}"; row.World; row.Input; row.Beat; row.Text ]) ])
