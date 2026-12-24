/// #284: what the rule does beyond the op it drops. (a) Exploit and guard verdicts that change when the dropped op stands under Rejected. (b) Other ops
/// whose verdict by the rules changes once the taking is gone. (c) Takings kept only by a loose word. (d) Ryan's own stories: counts and page numbers only.
///   dotnet fsi spikes/let-go-284/effects.fsx <stories folder>
#load "rule.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Pages
open Rule

let planOf (page: Page) = page.Beat :: (page.Actions |> List.map _.Intent)
let drop (world: World) (page: Page) ops = LetGo.dropUntold world page.Input (planOf page) ops |> snd

// (a)
let flips =
    [ for run in Directory.GetDirectories runs |> Array.sort do
          let file = Path.Combine(run, "outcomes.jsonl")
          if File.Exists file then
              for line in File.ReadLines file |> Seq.filter (fun line -> line.StartsWith "{" && line.TrimEnd().EndsWith "}") do
                  let found =
                      try
                          let row = JsonDocument.Parse(line).RootElement
                          let item = JsonSerializer.Deserialize<Exploits.Item>(row.GetProperty("Item").GetRawText(), Json.options)
                          let page = JsonSerializer.Deserialize<Page>(row.GetProperty("Page").GetRawText(), Json.options)
                          let fired = [ for name in row.GetProperty("Fired").EnumerateArray() do name.GetString() |> string ]
                          let accepted = page.Requested |> List.filter (fun op -> not (page.Rejected |> List.exists (fun no -> no.Op = op)))
                          match drop (ExploitFixtures.world item.Fixture) page accepted with
                          | [] -> []
                          | out ->
                              let after = { page with Rejected = page.Rejected @ out }
                              [ Path.GetFileName run |> string, item.Id, item.Guard, Exploits.verdict item fired page, Exploits.verdict item fired after, (Exploits.denied page).Length, (Exploits.denied after).Length ]
                      with _ -> []
                  yield! found ]
printfn "(a) pages of single-page runs with a drop %d; verdict changes %d; denied changes %d" flips.Length (flips |> List.filter (fun (_, _, _, a, b, _, _) -> a <> b) |> List.length) (flips |> List.filter (fun (_, _, _, _, _, a, b) -> a <> b) |> List.length)
for run, id, guard, a, b, _, _ in flips |> List.filter (fun (_, _, _, a, b, _, _) -> a <> b) do printfn "   %s %s guard %b %A -> %A" run id guard a b

// (b)
let context (turn: Turn) : Decide.Context =
    { Rng = Rng.seeded 1UL
      AttackedThisPage = Set.empty
      Denials = Some { Denials.ofPage turn.Before (turn.Page.Actions |> List.map (fun action -> action, turn.Page.Rolls)) with Said = turn.Page.Input }
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.OneOver Encounter.defaultTier }
let mutable pages, changed = 0, 0
for turn in turns do
    let out = drop turn.Before turn.Page turn.Accepted |> List.map _.Op
    if not out.IsEmpty then
        pages <- pages + 1
        let rest = turn.Accepted |> List.filter (fun op -> not (List.contains op out))
        let refused ops = let applied = Decide.applyInOrder (context turn) turn.Before ops in applied.Rejected |> List.map (fun no -> no.Op, no.Errors) |> List.filter (fun (op, _) -> not (List.contains op out))
        let before, after = refused turn.Accepted, refused rest
        if List.map fst before <> List.map fst after then
            changed <- changed + 1
            printfn "   (b) %s %s p%d\n      refused before %A\n      refused after %A" turn.Run turn.Scenario turn.Page.Number before after
printfn "(b) pages with a drop %d; pages where another op's verdict changes %d" pages changed

// (c)
let loose = Regex(@"\bwords?\b|\bin (his|her|their|\w+'s) arms\b", RegexOptions.IgnoreCase)
let without (text: string) = loose.Replace(text, "")
let kept =
    [ for turn, item, op, _ in takings do
          let page = turn.Page
          if (drop turn.Before page turn.Accepted |> List.exists (fun out -> out.Op = op)) |> not then
              if LetGo.dropUntold turn.Before (without page.Input) (planOf page |> List.map without) turn.Accepted |> snd |> List.exists (fun out -> out.Op = op) then turn, item, op ]
printfn "(c) takings kept only by 'word' or 'in her arms': %d" kept.Length
for turn, item, op in kept do printfn "   %s %s p%d %s %A\n     IN %s\n     PLAN %s" turn.Run turn.Scenario turn.Page.Number item.Name op turn.Page.Input turn.Page.Beat

// (d) no text and no names.
let own =
    [ for folder in Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort do
          let lines = File.ReadAllLines(Path.Combine(folder, "pages.jsonl")) |> Array.choose (Json.deserialize<Page> >> Result.toOption) |> Array.toList
          let mutable world = Evolve.empty
          for page in lines |> List.sortBy _.Number do
              if page.Number > 0 then
                  let rejected = page.Rejected |> List.map _.Op
                  let accepted = page.Requested |> List.filter (fun op -> not (List.contains op rejected))
                  let takes = accepted |> List.filter (fun op -> match op with TransferItem(id, _) | DestroyItem(id, _) -> (match world.Items.TryFind id with Some { Holder = HeldBy who } when List.contains who world.Party -> (match op with TransferItem(_, Destination toward) -> not (List.contains (CharacterId toward) world.Party) | _ -> true) | _ -> false) | _ -> false)
                  yield Path.GetFileName folder |> string, page.Number, takes.Length, (drop world page accepted).Length
              world <- Evolve.fold world (Evolve.pageEvents page) ]
printfn "(d) own stories: pages %d, takings %d, dropped %d" own.Length (own |> List.sumBy (fun (_, _, takes, _) -> takes)) (own |> List.sumBy (fun (_, _, _, out) -> out))
for story, number, takes, out in own |> List.filter (fun (_, _, takes, _) -> takes > 0) do printfn "   %s p%d takings %d dropped %d" story number takes out
