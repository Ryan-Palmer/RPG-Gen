/// After a turning point is told: do the heroes stay and act? What a rule would meet that ends the act by their deed
/// (docs/design/deed-turns.md). One of each plan; no model.
/// dotnet fsi spikes/deed-turns/after.fsx <first day> <words file, outside the repo; delete it first> <folder> ...
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1

let day (path: string) =
    let found = Regex.Match(path.Replace('\\', '/'), @"/(2026\d{4})-\d{6}")
    if found.Success then found.Groups[1].Value else "?"

let read (folder: DirectoryInfo) : Page list list =
    try
        match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
        | Ok story -> [ story.Pages ]
        | Error _ ->
            RPGGen.Eval.StoryJudge.readStories folder.FullName |> Result.defaultValue [] |> List.map (fun story -> List.ofSeq story.Pages)
    with _ -> []

let stories =
    [ for root in args[2..] do
          for file in Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories) do
              if day file = "?" || day file >= args[0] then
                  yield! read (DirectoryInfo(Path.GetDirectoryName file)) |> List.map (fun pages -> day file, pages) ]
    |> List.filter (fun (_, pages) -> pages.Length > 1)
    |> List.sortBy fst

type After = { Pages: int; ActOn: int option; Tried: int option; Lost: bool; LeftFirst: bool; Fight: bool }

let after (pages: Page array) (worlds: World array) at =
    let place = worlds[at].PartyLocation
    let later = [ at + 1 .. pages.Length - 1 ]
    // While they are at the place as the page begins.
    let there = later |> List.takeWhile (fun index -> worlds[index - 1].PartyLocation = place)
    let mine index id = List.contains id worlds[index - 1].Party

    let made index =
        pages[index].Rolls
        |> List.choose (function
            | Checked(who, _, _, _, won) when mine index who -> Some won
            | Contested(who, _, _, _, won) when mine index who -> Some won
            | Attacked(who, _, _, _, _, hit, _, _) when mine index who -> Some hit
            | _ -> None)

    let acts index = not (made index).IsEmpty || pages[index].Actions |> List.exists (fun action -> mine index action.Actor && (action.Kind.IsCast || action.Kind.IsUseFeature))
    let first test = there |> List.tryFindIndex test |> Option.map ((+) 1)
    let acted = first acts

    { Pages = later.Length
      ActOn = acted
      Tried = first (fun index -> pages[index].Round.IsNone)
      Lost = acted |> Option.exists (fun number -> let rolls = made (at + number) in not rolls.IsEmpty && not (List.exists id rolls))
      LeftFirst = acted.IsNone && there.Length < later.Length
      Fight = there |> List.exists (fun index -> pages[index].Round.IsSome) }

/// The dice of checks and blows on a page, with what each was for.
let rolls (page: Page) =
    page.Rolls
    |> List.choose (function
        | Checked(who, _, _, _, won)
        | Contested(who, _, _, _, won) -> Some(who, won)
        | Attacked(who, _, _, _, _, hit, _, _) -> Some(who, hit)
        | _ -> None)
    |> List.map (fun (who, won) ->
        let intents = page.Actions |> List.filter (fun action -> action.Actor = who) |> List.map _.Intent |> String.concat " + "
        let mark = if won then "WON" else "LOST"
        $"[{mark}: {intents}]")
    |> String.concat " "

let found =
    [ for _, pages in stories do
          let pages = Array.ofList pages
          let worlds = Pacing.worldsOf (List.ofArray pages) |> Array.ofList

          match worlds[worlds.Length - 1].Arc with
          | None -> ()
          | Some arc ->
              for index in 1 .. pages.Length - 1 do
                  for event in Evolve.pageEvents pages[index] do
                      match event with
                      | BeatReached(key, _) ->
                          match StoryArc.tryBeat key arc with
                          | Some beat when beat.Turn ->
                              yield beat.What, after pages worlds index

                              let next =
                                  [ index + 1 .. min (index + 3) (pages.Length - 1) ]
                                  |> List.map (fun at ->
                                      let stays = worlds[at - 1].PartyLocation = worlds[index].PartyLocation
                                      $"  p{pages[at].Number} here:{stays} TYPED: {pages[at].Input} || {pages[at].Summary} || ROLLS {rolls pages[at]}")

                              if not (File.Exists args[1]) || not (File.ReadAllText(args[1]).Contains beat.What) then
                                  File.AppendAllLines(args[1], $"\nEVENT: {beat.What}" :: next)
                          | _ -> ()
                      | _ -> () ]
    |> List.distinctBy fst
    |> List.map snd

let count test = found |> List.filter test |> List.length
printfn "turning points, one of each plan: %d; with a page after it: %d" found.Length (count (fun one -> one.Pages > 0))
for pages in 1 .. 4 do
    printfn "  first act with dice or magic at the place on page +%d: %d" pages (count (fun one -> one.ActOn = Some pages))
printfn "  later than that: %d" (count (fun one -> one.ActOn |> Option.exists (fun number -> number > 4)))
printfn "  left before any act: %d; no act and still there when the story stops: %d" (count _.LeftFirst) (count (fun one -> one.Pages > 0 && one.ActOn.IsNone && not one.LeftFirst))
printfn "  that first act lost all its rolls: %d of %d; a fight there: %d" (count _.Lost) (count _.ActOn.IsSome) (count _.Fight)

