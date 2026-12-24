// What each build gives the picture of each frozen page (evals/images/setting.jsonl), as JSON lines on stdout. No model.
// `dotnet fsi prompts.fsx <set file>`; with `--define:HEAD` for a build without #373-#375.
#load "../refs.fsx"

open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for scenario, _, pages in Images.readSet (Array.last fsi.CommandLineArgs) |> Result.defaultWith failwith do
    for page in pages do
        let shown = pages |> List.filter (fun other -> other.Number <= page.Number)
        let world = PlayersView.world shown (Illustrate.worldAt pages page.Number)
        let shot = Illustrate.shotOf page world
        let cast = Illustrate.cast world shot.Shot page.Cast

        // As `Illustrate.paint` draws them: with what a page has since changed in their look ("Now: ...").
        let looks = Portraits.at pages page.Number

        let cast =
            cast
            |> List.map (fun character ->
                match looks |> Map.tryFind character.Id with
                | Some(_, look) -> Portraits.drawn look character
                | None -> character)
#if HEAD
        let setting = World.tryLocation world.PartyLocation world
        let underSky = None
#else
        let setting = Illustrate.settingOf world shot page.Setting
        let underSky = page.Setting |> Option.map (fun setting -> [ setting.UnderSky; setting.LookFits ])
#endif
        {| Scenario = scenario
           Page = page.Number
           Seed = Illustrate.pageSeed scenario page.Number
           Cast = cast |> List.map (fun character -> Id.character character.Id)
           Setting = underSky
           Prompt = Illustrate.pagePrompt "" shot setting cast |}
        |> JsonSerializer.Serialize
        |> printfn "%s"
