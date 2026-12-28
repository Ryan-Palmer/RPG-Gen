// What a recast plan is held to, by code (docs/design/plan-people.md, marks 1, 2, 5 and 7). Written apart from `Recast`: it reads the plan as
// written beside the plan as changed, and shares none of its rules.
#load "../refs.fsx"

open System
open System.Text.RegularExpressions
open RPGGen.Core

let linesOf (plan: Event list) : (string * string) list =
    [ for event in plan do
          match event with
          | ArcDrafted arc ->
              yield! [ "throughline", arc.Throughline; "ending", arc.Ending; "situation", arc.Opening.Situation ]
              for act in arc.Acts do
                  yield "question", act.Question
                  yield "front", act.Front.Name
                  yield "wants of " + (act.Front.Owner |> Option.map StoryArc.castKey |> Option.defaultValue "-"), act.Front.Wants
                  for step in act.Front.Steps do yield "wants of " + (act.Front.Owner |> Option.map StoryArc.castKey |> Option.defaultValue "-"), step
          | _ -> ()
          let beats, cast =
              match event with
              | ArcDrafted arc -> arc.Beats, arc.Cast
              | ActDetailed(_, beats, cast) -> beats, cast
              | _ -> [], []
          for beat in beats do
              for text in beat.What :: beat.Lead :: (beat.Routes |> List.map _.Text) do yield "beat", text
          for entry in cast do
              for text in entry.Role :: Option.toList entry.Wants do yield "wants of " + StoryArc.castKey entry.Key, text ]

let castOf (plan: Event list) =
    plan |> List.collect (function ArcDrafted arc -> arc.Cast | ActDetailed(_, _, cast) -> cast | _ -> [])

let any words = Regex($@"\b(?:{words})\b", RegexOptions.IgnoreCase)
let band = any @"group|gang|band|crew|guild|syndicate|cabal|collection|network|cult|sect|order|society|family|patrol|collective|company|clan|squad|team|circle|crowd|trio|members|smugglers|thugs|urchins|enforcers|guards|people|men|women|officials|agents|merchants|sailors|scavengers|workers|kin|force|police|consortium|organization"
let isSingle (entry: CastEntry) =
    entry.Kind = CastPerson && entry.Bound.IsNone && entry.Pronouns.IsSome && entry.Pronouns <> Some Pronouns.It
    && not (entry.Pronouns = Some Pronouns.They && (band.IsMatch entry.Role || entry.Name.EndsWith "s"))

let words (text: string) = [ for found in Regex.Matches(text, @"[\p{L}\p{N}]+") -> found.Value ]
let gendered = any "he|him|his|himself|she|her|hers|herself|they|them|their|theirs|themselves"
/// Every word but the pronouns and the names that changed is where it was.
let masked (renames: (string * string) list) (text: string) =
    let text = gendered.Replace(text, "_").Replace("'s", "'").Replace("’s", "’")
    (text, renames) ||> List.fold (fun text (one, other) -> Regex.Replace(text, $@"\b(?:{Regex.Escape one}|{Regex.Escape other})\b", "#"))
    |> fun text -> Regex.Replace(text, @"#(?:\s#)+", "#")

let changedPeople (before: Event list) (after: Event list) =
    List.zip (castOf before) (castOf after) |> List.filter (fun (was, is) -> was.Name <> is.Name || was.Pronouns <> is.Pronouns)

let namePairs before after =
    [ for (was: CastEntry), (is: CastEntry) in changedPeople before after do
          let gone = List.except (words is.Name) (words was.Name)
          let come = List.except (words was.Name) (words is.Name)
          for word in gone do
              for other in come do word, other ]

/// The faults of one plan.
let faults (before: Event list) (after: Event list) =
    let pairs = namePairs before after
    let lines = List.zip (linesOf before) (linesOf after)
    [ for (_, was), (_, is) in lines do
          if masked pairs was <> masked pairs is then $"another word changed: {was} => {is}"
      for (was, is) in changedPeople before after do
          let gone = List.except (words is.Name) (words was.Name)
          for (place, wasText), (_, isText) in lines do
              for word in gone do
                  if List.contains word (words isText) then $"two names ({word}, {is.Name}): {isText}"
              let theirs = place = "wants of " + StoryArc.castKey is.Key || (words was.Name |> List.exists (fun word -> word.Length > 3 && not (List.contains (word.ToLowerInvariant()) (words wasText)) && List.contains word (words wasText)))
              if theirs && was.Pronouns <> is.Pronouns then
                  let left = if is.Pronouns = Some Pronouns.He then any "she|hers|herself" else any "he|him|his|himself"
                  if left.IsMatch isText then $"mixed pronouns ({is.Name}): {isText}"
      for other in castOf after |> List.map _.Name |> List.countBy id |> List.filter (fun (_, count) -> count > 1) do $"two of one name: {fst other}" ]

let share (people: CastEntry list) =
    [ for one in [ Pronouns.He; Pronouns.She; Pronouns.They ] do
          let count = people |> List.filter (fun person -> person.Pronouns = Some one) |> List.length
          $"{one} {count} ({100.0 * float count / float (max 1 people.Length):F1}%%)" ]
    |> String.concat ", "

let report (results: (World * Event list * Event list) list) =
    let single pick = results |> List.collect (pick >> castOf >> List.filter isSingle)
    printfn $"{results.Length} plans"
    printfn $"single people as written: {single (fun (_, before, _) -> before) |> share}"
    printfn $"single people as changed: {single (fun (_, _, after) -> after) |> share}"
    let changed = results |> List.collect (fun (_, before, after) -> changedPeople before after)
    printfn $"people changed: {changed.Length}, plans with one: {results |> List.filter (fun (_, b, a) -> not (changedPeople b a).IsEmpty) |> List.length}"
    printfn $"  men dealt: {changed |> List.filter (fun (was, _) -> was.Pronouns = Some Pronouns.He) |> List.map snd |> share}"
    let found = results |> List.collect (fun (_, before, after) -> faults before after)
    printfn $"faults: {found.Length}"
    for fault in found |> List.truncate 40 do printfn $"  {fault}"

let show count (results: (World * Event list * Event list) list) =
    for _, before, after in results |> List.sortBy (fun (_, before, _) -> hash (linesOf before |> List.head |> snd) % 9973) |> List.filter (fun (_, b, a) -> not (changedPeople b a).IsEmpty) |> List.truncate count do
        printfn ""
        for was, is in changedPeople before after do printfn "* %s (%A) => %s (%A)" was.Name was.Pronouns.Value is.Name is.Pronouns.Value
        for (_, was), (_, is) in List.zip (linesOf before) (linesOf after) do if was <> is then printfn "    %s" is
        for was, is in changedPeople before after do printfn "    [%s] %s | %s" is.Name is.Role (defaultArg is.Wants "")
