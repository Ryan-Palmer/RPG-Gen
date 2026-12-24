// #392: things the player's line gives a member ("her dagger") that code's own object check says they have not got, over the
// saved turn pages. No model. The phrases are found by a rough pattern, for counting only, never for play.
// dotnet fsi spikes/refused-acts/claims.fsx <runs folder> <out.tsv> [first run]
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, out, first =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], (fsi.CommandLineArgs |> Array.tryItem 3 |> Option.defaultValue "")

let turnPages =
    [ for story in Saved.stories runs do
          if String.CompareOrdinal(fst story, first) >= 0 then
              yield! Saved.turns story |> List.filter _.Page.Round.IsNone ]
    |> List.distinctBy (fun turn -> turn.Story, turn.Page.Number, turn.Page.Input)

let stops =
    set (("and or but to into onto in on at against with from for of over under across through toward towards while as then by near around behind before after around beneath beside above along up down out off away is are was be so if that which who until without deep high low wide open against" : string).Split ' ')

/// "her X": the words after a possessive up to the first small word, at most three.
let phrases (input: string) =
    Regex.Matches(Cues.outsideQuotes input, @"\b(his|her|their|my)\s+((?:[a-z][a-z'’-]*\s*){1,4})", RegexOptions.IgnoreCase)
    |> Seq.map (fun found ->
        let words =
            found.Groups[2].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            |> Array.takeWhile (fun word -> not (stops.Contains(word.ToLowerInvariant())) && not (word.EndsWith "ly"))
            |> Array.truncate 3
        found.Index, words)
    |> Seq.filter (snd >> Array.isEmpty >> not)
    |> List.ofSeq

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

let found =
    [ for turn in turnPages do
          let input = turn.Page.Input
          for at, words in phrases input do
              let owner =
                  turn.Before.Party
                  |> List.choose turn.Before.Characters.TryFind
                  |> List.collect (fun member' -> Cues.namingWords member'.Name |> Seq.collect (fun word -> Regex.Matches(input.Substring(0, at), Cues.boundedPattern "A-Za-z0-9" word) |> Seq.map (fun hit -> hit.Index, member')) |> List.ofSeq)
                  |> List.sortBy fst
                  |> List.tryLast
                  |> Option.map snd
              match owner with
              | None -> ()
              | Some actor ->
                  // The whole phrase, then shorter: the check matches any of its words.
                  let phrase = String.concat " " words
                  let missing = Objects.check turn.Before actor input (Some phrase)
                  let itemWords (id: CharacterId) = World.itemsHeldBy id turn.Before |> List.map (_.Name >> Objects.words) |> Set.unionMany
                  let head = Objects.words (Array.last words)
                  let mine = Set.union (itemWords actor.Id) (Objects.words (actor.Visual + " " + actor.Concept + " " + actor.Description))
                  let others = turn.Before.Party |> List.filter ((<>) actor.Id) |> List.map itemWords |> Set.unionMany
                  let theirs = missing.IsNone && (Set.intersect head mine).IsEmpty && not (Set.intersect head others).IsEmpty
                  let refusal = turn.Page.Rolls |> List.tryPick (function Refused(who, why) when who = actor.Id -> Some why | _ -> None)
                  match missing, theirs with
                  | None, false -> ()
                  | _ -> turn, actor, phrase, (if theirs then "another member's" else "nobody's"), refusal ]
    |> List.distinctBy (fun (turn, actor, phrase, _, _) -> turn.Story, turn.Run, turn.Page.Number, actor.Id, phrase)

printfn $"turn pages (distinct lines) {turnPages.Length}"
for (whose, refused), count in found |> List.countBy (fun (_, _, _, whose, refusal) -> whose, (match refusal with None -> "act played" | Some why when Regex.IsMatch(why, " has no |not holding|has no weapon") -> "refused for a thing" | Some _ -> "refused for something else")) |> List.sort do
    printfn $"  {whose}: {refused}: {count}"

File.WriteAllLines(out,
    [ for turn, actor, phrase, whose, refusal in found ->
          String.Join("\t", [ whose; turn.Run; turn.Story; string turn.Page.Number; actor.Name; phrase; refusal |> Option.defaultValue "-" |> clean; clean turn.Page.Input; clean turn.Page.Beat; clean turn.Page.Narration ]) ])
