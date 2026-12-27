/// #392: "his/her/their X" where a thing of that name is here but another holds it, or it lies on the ground: the object check
/// lets these pass (it knows the word). Pages that runs since a date wrote. No model.
/// dotnet fsi spikes/false-claims-392/others.fsx <out.tsv> [first run]
#load "written.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let out, first =
    fsi.CommandLineArgs[1], (fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261224")

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

let rows =
    Written.pages first
    |> List.collect (fun turn ->
        let world, input = turn.Before, turn.Page.Input
        let party = world.Party |> List.choose world.Characters.TryFind
        [ for found in Regex.Matches(Cues.outsideQuotes input, @"\b(his|her|their|my)\s+(?<thing>(?:[a-z][a-z'’-]*\s*){1,3})", RegexOptions.IgnoreCase) do
              let named =
                  party
                  |> List.collect (fun hero -> Cues.namingWords hero.Name |> Seq.collect (fun word -> Regex.Matches(input.Substring(0, found.Index), Cues.boundedPattern "A-Za-z0-9" word) |> Seq.map (fun hit -> hit.Index, hero)) |> List.ofSeq)
                  |> List.sortBy fst |> List.tryLast |> Option.map snd
              match named with
              | None -> ()
              | Some hero ->
                  let words = found.Groups["thing"].Value.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries) |> set
                  let head (item: Item) = item.Name.ToLowerInvariant().Split ' ' |> Array.last
                  let here = world.Items.Values |> Seq.filter (fun item -> words.Contains(head item) || (head item).EndsWith "sword" && words.Contains "sword") |> List.ofSeq
                  if not here.IsEmpty && here |> List.forall (fun item -> item.Holder <> HeldBy hero.Id) then
                      let tells (text: string) = here |> List.exists (fun item -> Regex.IsMatch(text, $@"\b{Regex.Escape(head item)}", RegexOptions.IgnoreCase))
                      let earlier = turn.Earlier |> List.exists (fun page -> Regex.IsMatch(page.Narration, $@"{hero.Name}[^.]*\b{Regex.Escape(head here.Head)}", RegexOptions.IgnoreCase))
                      let sentence = Regex.Split(clean turn.Page.Narration, @"(?<=[.!?])\s+") |> Array.filter tells |> String.concat " / "
                      String.Join("\t", [ turn.Run; turn.Story; string turn.Page.Number; (if turn.Page.Round.IsSome then "fight" else "-"); hero.Name; clean found.Value; here |> List.map (fun item -> clean $"{item.Name}@{item.Holder}") |> String.concat ", "
                                          (if earlier then "told before" else "-"); turn.Page.Rolls |> List.choose (function Refused(who, why) when who = hero.Id -> Some why | _ -> None) |> String.concat ";"; clean input; sentence ]) ])
    |> List.distinct

printfn "%d" rows.Length
File.WriteAllLines(out, rows)
