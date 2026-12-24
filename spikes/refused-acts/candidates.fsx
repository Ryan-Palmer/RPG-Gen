// #392: lines whose claim code cannot vouch for, one a story, in a fixed random order, with the story's own words on the
// thing: to be labelled by hand (FALSE, TRUE or OTHER) before any run. No model.
// dotnet fsi spikes/refused-acts/candidates.fsx <runs folder> <out.tsv> <first run>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, out, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let stops =
    set (("and or but to into onto in on at against with from for of over under across through toward towards while as then by near around behind before after beneath beside above along up down out off away is are was be so if that which who until without deep high low wide open" : string).Split ' ')

let phrases (input: string) =
    Regex.Matches(Cues.outsideQuotes input, @"\b(his|her|their|my)\s+((?:[a-z][a-z'’-]*\s*){1,4})", RegexOptions.IgnoreCase)
    |> Seq.map (fun found ->
        found.Index,
        found.Groups[2].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        |> Array.takeWhile (fun word -> not (stops.Contains(word.ToLowerInvariant())) && not (word.EndsWith "ly"))
        |> Array.truncate 3)
    |> Seq.filter (snd >> Array.isEmpty >> not)
    |> List.ofSeq

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

let found =
    [ for story in Saved.stories runs do
          if String.CompareOrdinal(fst story, first) >= 0 then
              for turn in Saved.turns story do
                  let refused = turn.Page.Rolls |> List.exists _.IsRefused
                  if turn.Page.Round.IsNone && not refused then
                      let input = turn.Page.Input
                      for at, words in phrases input do
                          let owner =
                              turn.Before.Party
                              |> List.choose turn.Before.Characters.TryFind
                              |> List.collect (fun character -> Cues.namingWords character.Name |> Seq.collect (fun word -> Regex.Matches(input.Substring(0, at), Cues.boundedPattern "A-Za-z0-9" word) |> Seq.map (fun hit -> hit.Index, character)) |> List.ofSeq)
                              |> List.sortBy fst |> List.tryLast |> Option.map snd
                          match owner with
                          | Some actor ->
                              let claim: Claims.Claim = { Actor = actor.Id; Words = String.concat " " words }
                              if not (Claims.doubtful turn.Before input [] [ claim ]).IsEmpty then
                                  yield turn, actor, claim
                          | None -> () ]
    |> List.distinctBy (fun (turn, _, claim) -> turn.Story, turn.Page.Input, claim.Words)

let shuffled = found |> List.randomShuffleWith (Random 392)
printfn $"{found.Length} claims code cannot vouch for"
File.WriteAllLines(out,
    [ for turn, actor, claim in shuffled ->
          let sheet = World.itemsHeldBy actor.Id turn.Before |> List.map _.Name |> String.concat ", "
          let told = Claims.told turn.Earlier actor claim.Words |> List.map clean |> String.concat " // "
          String.Join("\t", turn.Run, turn.Story, turn.Page.Number, Id.character actor.Id, claim.Words, sheet, clean turn.Page.Input, told) ])
