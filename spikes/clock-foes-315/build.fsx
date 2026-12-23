// #315: the 17 played cases: #286's clock cases (11bf7437), each with who comes as a fresh reader said (comes.json).
// Then checked with no model: the first plot step brings that foe, or says why it cannot.
// Usage: dotnet fsi spikes/clock-foes-315/build.fsx <folder with clock-*.json> [write]
#load "../refs.fsx"
open System.IO
open System.Text.Json
open System.Text.Json.Nodes
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let folder = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "evals", "scenarios", "clocks")

if fsi.CommandLineArgs.Length > 2 then
    Directory.CreateDirectory folder |> ignore
    let comes = JsonNode.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "comes.json")))
    for file in Directory.GetFiles(fsi.CommandLineArgs[1], "clock-*.json") do
        let name = Path.GetFileNameWithoutExtension file
        let scenario = JsonNode.Parse(File.ReadAllText file)
        scenario["from"].["Comes"] <- comes[name].DeepClone()
        File.WriteAllText(Path.Combine(folder, name + ".json"), scenario.ToJsonString(JsonSerializerOptions(WriteIndented = true)).Replace("\r\n", "\n") + "\n")

let no: DangerStep.Ask = fun _ _ _ _ -> Task.FromResult false

for scenario in Runner.loadScenarios folder do
    let pages = Runner.startPages Context.repoRoot scenario
    let world = Evolve.ofPages pages
    let advanced = Notebook.advance pages Notebook.noAnswers
    let after, _ = (DangerStep.step no pages world.Notebook advanced).GetAwaiter().GetResult()
    let foes = Encounter.foesAt world world.PartyLocation |> List.map _.Name |> String.concat ", "
    printfn "%s p%d  %A | foes here: %s | may begin: %b" scenario.Name (List.last pages).Number (after.Danger |> Option.map _.Stage) foes (Dangers.mayBegin pages world)
