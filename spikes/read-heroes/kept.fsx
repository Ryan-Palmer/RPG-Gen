// Every hero of the saved eval stories, kept in the library from each story's last page and built again (no model).
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let ends =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            File.ReadLines(Path.Combine(run, "pages.jsonl"))
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption) |> Seq.toList
            |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
            |> List.map (snd >> List.map _.Page >> List.sortBy _.Number)
            |> List.filter (List.mapi (fun at page -> page.Number = at) >> List.forall id)
            |> List.map (fun pages -> Evolve.fold Evolve.empty (Evolve.pageEvents pages.Head), Evolve.ofPages pages)
            |> List.toArray
        with _ -> [||])
let said = 
    ends |> Array.Parallel.collect (fun (first, last) ->
        [| for id in last.Party do
            let who = last.Characters[id]
            match CharacterLibrary.fromStory who with
            | None -> yield (if World.isAnimal who then "animal, not kept" else "no class, not kept"), who.Name
            | Some kept ->
                yield "kept", ""
                yield "different heroes", $"{kept.Hero}"
                yield $"kept from level {who.Level}", ""
                for fault in CharacterLibrary.faults kept do yield "FAULT " + fault.Replace(who.Name, "X"), who.Name
                match first.Characters.TryFind id, Creation.pc { kept.Hero with Pronouns = kept.Hero.Pronouns |> Option.orElse (Some Pronouns.They) } with
                | Some was, Ok spec ->
                    let sheetOf hero = Creation.pc { hero with Creation.PcChoice.Pronouns = Some Pronouns.They } |> Result.toOption
                    let asMade = CharacterLibrary.fromStory was |> Option.bind (fun first -> sheetOf first.Hero) |> Option.map _.Abilities
                    if asMade = Some was.Abilities then yield "scores that the form can make", ""
                    if asMade = Some was.Abilities && was.Abilities <> spec.Abilities then yield "FAULT and they come back otherwise", who.Name
                    if was.Abilities <> spec.Abilities then yield "other scores than at the start", $"{who.Name} {was.Abilities} -> {spec.Abilities}"
                    if was.SkillProficiencies <> set spec.Skills then yield "other skills", $"{who.Name} {was.SkillProficiencies} -> {spec.Skills}"
                    if was.Expertise <> set spec.Expertise then yield "other expertise", $"{who.Name}"
                    if was.Visual <> spec.Visual then yield "other looks", $"{who.Name}: {was.Visual} -> {spec.Visual}"
                    if was.Concept <> spec.Concept then yield "other concept", $"{who.Name}: {was.Concept} -> {spec.Concept}"
                | None, Ok _ -> yield "joined in the story", who.Name
                | _ -> () |])
said |> Array.groupBy fst |> Array.sortBy fst |> Array.iter (fun (what, all) -> printfn "%d %s (%d different) e.g. %s" all.Length what (all |> Array.distinct |> Array.length) (all |> Array.countBy snd |> Array.sortByDescending snd |> Array.truncate 3 |> Array.map (fun (n, c) -> $"{c}x {n}") |> String.concat " || "))
