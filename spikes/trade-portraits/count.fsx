// How often has a trader a portrait at the first press on Trade (#328)? No model: over the saved stories, the page on which
// the button first shows, and whether the picture of an earlier page, or of that page itself, shows the trader. Numbers only.
#load "../gold-books/pages.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open Pages

let ryans = Directory.GetDirectories "I:/Repos/RPGGen/stories" |> Array.map Path.GetFileName |> Set.ofArray

/// Played by hand, where their folders are still there. The player's own stories stay shut.
let byHand =
    "I:/Repos/RPGGen/.run/night/evening-stories/evening6/stories"
    :: ([ "options-298-bc0c09/.run/rehearsal-long"
          "options-298-bc0c09/.run/rehearsal-fights"
          "objective-leakey-f142b1/.run/rehearsal-evening"
          "festive-gould-b79049/.run/rehearsal-people"
          "affectionate-goldwasser-486196/.run/reh" ]
        |> List.map (fun folder -> $"I:/Repos/RPGGen/.claude/worktrees/{folder}/stories"))
    |> List.filter Directory.Exists
    |> List.collect (Directory.GetDirectories >> Array.toList)
    |> List.filter (fun story -> not (ryans.Contains(Path.GetFileName story)) && File.Exists(Path.Combine(story, "pages.jsonl")))
    |> List.choose (fun story ->
        match Store.load (Store.StoriesRoot(Path.GetDirectoryName story)) (Path.GetFileName story) with
        | Ok told -> Some("hand", told.Pages |> List.sortBy _.Number)
        | Error _ -> None)

let byModel =
    all
    |> List.filter _.IsPlay
    |> List.groupBy (fun turn -> turn.Run, turn.Story)
    |> List.map (fun (_, turns) ->
        let last = turns |> List.maxBy _.Page.Number
        "eval", last.Earlier @ [ last.Page ])

/// Who the picture of page `number` shows, as the engraver takes them.
let shownOn (pages: Page list) (number: int) =
    let page = pages |> List.find (fun page -> page.Number = number)
    let world = PlayersView.world (pages |> List.filter (fun page -> page.Number <= number)) (Illustrate.worldAt pages number)
    Illustrate.cast world (Illustrate.shotOf page world).Shot page.Cast |> List.map _.Id |> set

let rows =
    [ for source, pages in byModel @ byHand do
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

          let first =
              List.zip pages worlds
              |> List.collect (fun (page, world) ->
                  world.Shops.Keys
                  |> Seq.filter (fun id -> not (List.contains id world.Party) && (Trade.shopOf world id).IsOk)
                  |> Seq.map (fun id -> id, page.Number)
                  |> Seq.toList)
              |> List.groupBy fst
              |> List.map (fun (id, seen) -> id, seen |> List.map snd |> List.min)

          for id, number in first do
              let drawn = pages |> List.filter (fun page -> page.Number <= number && (shownOn pages page.Number).Contains id) |> List.map _.Number
              let later = pages |> List.tryFind (fun page -> page.Number > number && (shownOn pages page.Number).Contains id) |> Option.map _.Number

              let kind =
                  if drawn |> List.exists (fun on -> on < number) then "1 on an earlier page"
                  elif not drawn.IsEmpty then "2 with this page's own picture"
                  elif later.IsSome then "3 only on a later page"
                  else "4 never"

              // The plot step opens some shops after the picture: a drawing asked for with the picture would miss those.
              let page = pages |> List.find (fun page -> page.Number = number)
              let before = pages |> List.filter (fun page -> page.Number < number) |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
              let early = (Evolve.fold before page.Events).Shops.ContainsKey id
              source, kind, page.Cast.IsSome, early, (id, page.Input, page.Narration) ]
    // A run that goes on from another holds its pages too.
    |> List.distinctBy (fun (_, _, _, _, first) -> first)
    |> List.map (fun (source, kind, asked, early, _) -> source, kind, asked, early)

for source, kept in ("both", rows) :: (rows |> List.groupBy (fun (source, _, _, _) -> source)) do
    printfn $"{source}: {kept.Length} traders"
    for kind, some in kept |> List.countBy (fun (_, kind, _, _) -> kind) |> List.sort do
        printfn $"  {kind}: {some} ({100 * some / kept.Length} %%)"
    let asked = kept |> List.filter (fun (_, _, asked, _) -> asked) |> _.Length
    printfn $"  the shop was there before the picture: {kept |> List.filter (fun (_, _, _, early) -> early) |> _.Length}"
    printfn $"  the page has the picture's own answer who is in it: {asked}"
