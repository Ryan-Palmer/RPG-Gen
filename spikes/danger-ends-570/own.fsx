// The endings that the story's own cast caused: is the danger's foe itself of the cast, or did another join it? (#570)
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval
for line in File.ReadLines ".run/ends.jsonl" do
    let row = JsonDocument.Parse(line).RootElement
    let text (name: string) = row.GetProperty(name).GetString()
    if (text "Why").StartsWith "unfair" then
        let page = row.GetProperty("Page").GetInt32()
        for scenario, seed, pages in Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", text "Run", "pages.jsonl")) |> Result.defaultValue [] do
            if $"{scenario}/{seed}" = text "Story" then
                let upTo = pages |> List.filter (fun one -> one.Number <= page)
                let world = Evolve.ofPages upTo
                let foes = Encounter.foesAt world world.PartyLocation
                let one (foe: Character) = $"{foe.Name} {foe.StatBlock} xp {Encounter.xp foe} cast {Dangers.isCast world foe.Id}"
                printfn "%s %s p%d foe %s limit %d: %A" (text "Run") (text "Story") page (text "Foe") (Dangers.limit world) (foes |> List.map one)
