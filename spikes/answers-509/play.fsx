// #509: the play test. No model. Usage, after a build: dotnet fsi play.fsx acts <head run> <new run> <out folder>
// Writes the blind list of every party attack in the plans of both arms (list.md, key.jsonl).
//        dotnet fsi play.fsx count <head run> <new run> <out folder>: after r1.txt and r2.txt are there, marks 5 and 6 and the waits.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let mode, folder = args[1], args[4]

let load run =
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
    | Ok stories -> [ for story, seed, pages in stories -> $"{story}/{seed}", List.toArray pages ]
    | Error error -> failwithf "%A" error

let arms = [ "head", load args[2]; "new", load args[3] ]

type Attack = { Arm: string; Story: string; Index: int; Hero: CharacterId; Name: string; Input: string; Kept: bool; Taken: bool }

let attacks =
    [ for arm, stories in arms do
          for story, pages in stories do
              for index in 1 .. pages.Length - 1 do
                  let page = pages[index]

                  match page.Interpreted with
                  | Some plan when page.Round.IsNone || page.Round = Some 1 ->
                      let world = Evolve.ofPages (Array.toList pages[.. index - 1])

                      if world.Combat.IsNone then
                          for act in plan.Answer do
                              if act.Kind.IsAttack && List.contains act.Actor world.Party then
                                  let ended = page.Actions |> List.filter (fun last -> last.Actor = act.Actor)

                                  { Arm = arm
                                    Story = story
                                    Index = index
                                    Hero = act.Actor
                                    Name = world.Characters[act.Actor].Name
                                    Input = page.Input.ReplaceLineEndings " "
                                    Kept = ended |> List.exists _.Kind.IsAttack
                                    Taken =
                                      ended
                                      |> List.exists (fun last ->
                                          match last.Kind with
                                          | NoRoll reason -> reason = "no blow is struck"
                                          | _ -> false) }
                  | _ -> () ]

let hash (text: string) =
    Security.Cryptography.MD5.HashData(Text.Encoding.UTF8.GetBytes("play" + text)) |> Convert.ToHexString

let lines = attacks |> List.map (fun attack -> attack.Name, attack.Input) |> List.distinct |> List.sortBy (fun (name, input) -> hash (name + input))
let ids = lines |> List.mapi (fun index line -> line, $"K{index + 1}") |> Map.ofList

if mode = "acts" then
    Directory.CreateDirectory folder |> ignore
    File.WriteAllLines(Path.Combine(folder, "list.md"), [ for name, input in lines -> $"{ids[name, input]} | {name} | {input}" ])

    for arm, stories in arms do
        let mine = attacks |> List.filter (fun attack -> attack.Arm = arm)
        printfn "%s: %d stories, %d pages, %d attacks planned" arm stories.Length (stories |> List.sumBy (fun (_, pages) -> pages.Length)) mine.Length

    printfn "%d different lines" lines.Length
else
    let read name =
        File.ReadAllLines(Path.Combine(folder, name))
        |> Array.filter (fun line -> line.Trim() <> "")
        |> Array.map (fun line -> let parts = line.Trim().Split ' ' in parts[0], parts[1])
        |> Map.ofArray

    let first, second = read "r1.txt", read "r2.txt"
    let none = set [ "READY"; "PREPARES"; "OTHER" ]

    let judged attack =
        match first[ids[attack.Name, attack.Input]], second[ids[attack.Name, attack.Input]] with
        | "BLOW", "BLOW" -> "blow"
        | one, two when none.Contains one && none.Contains two -> "none"
        | "BLOW", _
        | _, "BLOW" -> "split"
        | _ -> "doubt"

    let same = lines |> List.filter (fun line -> first[ids[line]] = second[ids[line]]) |> List.length
    printfn "readers agree on %d of %d" same lines.Length

    let isParty (world: World) id = List.contains id world.Party

    /// What a fight that began on page `index` cost: surprise, who is first in the order, the party's hit points lost to the end of round 1, heroes down in the fight.
    let cost (pages: Page array) index =
        let world = Evolve.ofPages (Array.toList pages[.. index - 1])
        let combat = pages[index].Events |> List.tryPick (function FightBegan combat -> Some combat | _ -> None)
        let opening = if pages[index].Round = Some 1 then [ pages[index] ] else [ yield pages[index]; if index + 1 < pages.Length then yield pages[index + 1] ]

        let hurt = opening |> List.sumBy (fun page -> page.Events |> List.sumBy (function Damaged(who, amount, _, _, _) when isParty world who -> amount | _ -> 0))

        let fight =
            pages[index..] |> Array.toList |> List.takeWhile (fun page -> page.Round.IsSome || page.Number = pages[index].Number)

        let down = fight |> List.sumBy (fun page -> page.Events |> List.filter (function LifeChanged(who, life) when isParty world who -> life <> Alive | _ -> false) |> List.length)
        let foeFirst = combat |> Option.bind (fun combat -> List.tryHead combat.Order) |> Option.exists (fun first -> not (isParty world first.Id))
        let surprised = pages[index].Requested |> List.exists (function StartFight(_, surprised, _) -> surprised | _ -> false)
        foeFirst, surprised, hurt, down

    for arm, stories in arms do
        let mine = attacks |> List.filter (fun attack -> attack.Arm = arm)
        let pages: Map<string, Page array> = Map.ofList stories
        let pageOf story index : Page = pages.[story].[index]
        let began = mine |> List.filter (fun attack -> attack.Kept && (pageOf attack.Story attack.Index).Round = Some 1 && ((pageOf attack.Story attack.Index).Events |> List.exists _.IsFightBegan)) |> List.groupBy (fun attack -> attack.Story, attack.Index)
        let kind (_, group) = let all = group |> List.map judged in if List.contains "blow" all then "blow" elif List.forall ((=) "none") all then "none" else "doubt"
        printfn "\n%s: fights the party began %d: %A" arm began.Length (began |> List.countBy kind)
        let taken = mine |> List.filter _.Taken
        printfn "attacks taken away %d: %A" taken.Length (taken |> List.countBy judged)

        for attack in taken |> List.filter (fun attack -> List.contains (judged attack) [ "blow"; "split" ]) do
            printfn "  CHECK %s page %d %s | %s" attack.Story attack.Index attack.Name attack.Input

        let allFights = [ for story, all in stories do for index in 1 .. all.Length - 1 do if all[index].Events |> List.exists _.IsFightBegan then story, index ]
        printfn "all fights %d, of them begun by the foes' side as a page closed %d" allFights.Length (allFights |> List.filter (fun (story, index) -> (pageOf story index).Round.IsNone) |> List.length)

        // The waits: a page where every planned blow is no blow.
        let waited = mine |> List.groupBy (fun attack -> attack.Story, attack.Index) |> List.filter (fun (_, group) -> group |> List.forall (fun attack -> judged attack = "none"))
        let outcomes =
            waited
            |> List.map (fun ((story, index), _) ->
                let all: Page array = pages[story]

                match [ index .. min (index + 2) (all.Length - 1) ] |> List.tryFind (fun at -> all[at].Events |> List.exists _.IsFightBegan) with
                | None -> (if all.Length - 1 < index + 2 then "no fight, story over" else "no fight in 2 pages"), None
                | Some at when all[at].Round = Some 1 -> (if at = index then "the false attack began it" else "a later party act began it"), Some(cost all at)
                | Some at -> "the foes' side began it", Some(cost all at))

        for group, rows in outcomes |> List.groupBy fst do
            let costs = rows |> List.choose snd
            printfn "  waited, then %s: %d | foe first %d, party surprised %d | hit points lost by the end of round 1: %A | heroes down %d" group rows.Length (costs |> List.filter (fun (foe, _, _, _) -> foe) |> List.length) (costs |> List.filter (fun (_, surprised, _, _) -> surprised) |> List.length) (costs |> List.map (fun (_, _, hurt, _) -> hurt)) (costs |> List.sumBy (fun (_, _, _, down) -> down))

        // Added after the run was read: each wait, each fight the foes' side began, and what the whole run cost.
        let hurtIn (all: Page array) from last = [ for at in from .. min last (all.Length - 1) do for event in all[at].Events do match event with Damaged(who, amount, _, _, _) when isParty (Evolve.ofPages (Array.toList all[.. at - 1])) who -> amount | _ -> () ] |> List.sum
        printfn "by story: %s" (stories |> List.map (fun (_, all) -> string (hurtIn all 1 999)) |> String.concat ",")
        printfn "party hit points lost, whole run: %d over %d stories; stories with a hero down %d" (stories |> List.sumBy (fun (_, all) -> hurtIn all 1 999)) stories.Length (stories |> List.filter (fun (_, all) -> all[1..] |> Array.exists (fun page -> page.Events |> List.exists (function LifeChanged(who, life) when who.ToString() <> "" && life <> Alive && isParty (Evolve.ofPages (Array.toList all)) who -> true | _ -> false))) |> List.length)
        for ((story, index), group), (name, _) in List.zip waited outcomes do
            let all: Page array = pages[story]
            printfn "WAIT %s p%d of %d | kept %d taken %d | %s | hurt this page and next two %d, to the end %d" story index (all.Length - 1) (group |> List.filter _.Kept |> List.length) (group |> List.filter _.Taken |> List.length) name (hurtIn all index (index + 2)) (hurtIn all index 999)
        for story, index in allFights do
            let page = pageOf story index
            if page.Round.IsNone then
                let before = waited |> List.filter (fun ((name, at), _) -> name = story && at <= index) |> List.map (fun ((_, at), _) -> at)
                let foe, surprised, hurt, down = cost pages[story] index
                printfn "FOE-BEGAN %s p%d | waits before %A | foe first %b surprised %b hurt r1 %d down %d | requested %A" story index before foe surprised hurt down (page.Requested |> List.choose (function StartFight _ -> Some "StartFight" | _ -> None))
        let keptFalse = mine |> List.filter (fun attack -> attack.Kept && judged attack <> "blow")
        printfn "kept, not a blow: %A" (keptFalse |> List.map (fun attack -> attack.Story, attack.Index, attack.Name, judged attack, (pageOf attack.Story attack.Index).Round))

        for attack in taken do
            printfn "TAKEN %s %s p%d %s" ids[attack.Name, attack.Input] attack.Story attack.Index first[ids[attack.Name, attack.Input]]

        // Fights on a round page that no kept attack of the plan began.
        for story, index in allFights do
            if (pageOf story index).Round.IsSome && not (began |> List.exists (fun (key, _) -> key = (story, index))) then
                let page = pageOf story index
                printfn "UNREAD %s p%d | %s | plan %A | played %A" story index page.Input (page.Interpreted |> Option.map _.Answer) page.Actions
