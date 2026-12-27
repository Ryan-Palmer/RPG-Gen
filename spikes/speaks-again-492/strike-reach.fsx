// #492: does #509's live strike question reach the answers of section 15's gate? The real `askStrike` on every hero act in
// the Interpreter's saved plans, from the page after a warning to the page the danger ends. The model client answers nothing and
// counts what it is asked, so no GPU is used. A superset of the 11 plain answers, whose page numbers were not kept.
//   dotnet fsi spikes/speaks-again-492/strike-reach.fsx
#load "../story-bugs/saved.fsx"

open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Silent() =
    inherit HttpMessageHandler()
    override _.SendAsync(_, _) = Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest))

let engine = Shared.create (new HttpClient(new Silent())) Llm.defaults
let stage (page: Page) = page.Plotted |> Option.bind _.Danger |> Option.map _.Stage

let isAsked world input act =
    let _, calls = (SideQuestions.askStrike engine world input act CancellationToken.None).GetAwaiter().GetResult()
    calls |> List.exists (fun call -> call.Agent = "strikeasked")

let rows =
    [ for story, turns in
          Saved.stories "I:/Repos/RPGGen/evals/runs"
          |> Seq.filter (fun (run, _) -> run = "20261225-075548-492-gate-new")
          |> Seq.collect Saved.turns
          |> Seq.toList
          |> List.groupBy _.Story do
          let isOpen (turn: Saved.Turn) =
              match (List.last turn.Earlier).Plotted |> Option.bind _.Danger with
              | Some danger -> not danger.Stage.IsOver
              | None -> false

          for turn in turns |> List.filter (fun turn -> not turn.Earlier.IsEmpty && isOpen turn) do
              let world = Evolve.ofPages turn.Earlier

              // A page inside a fight is not an answer to a warning.
              if world.Combat.IsNone then
                  for act in turn.Page.Interpreted |> Option.map _.Answer |> Option.defaultValue [] do
                      if world.Party |> List.contains act.Actor then
                          let kind =
                              match act.Kind with
                              | Check(_, check, _, _, _) -> $"{check}".Replace("SkillCheck ", "")
                              | Attack _ -> "ATTACK"
                              | kind -> kind.GetType().Name

                          story, turn.Page.Number, kind, isAsked world turn.Page.Input act, turn.Page.Events |> List.exists _.IsFightBegan ]

printfn $"hero acts while a danger waits: {rows.Length}"

for kind, acts in rows |> List.groupBy (fun (_, _, kind, _, _) -> kind) |> List.sortByDescending (snd >> List.length) do
    let asked = acts |> List.filter (fun (_, _, _, asked, _) -> asked) |> List.length
    printfn $"  {kind, -22} {acts.Length, 3}  asked {asked}"

for story, number, kind, _, _ in rows do
    if kind = "ATTACK" then
        printfn $"attack: {story} p{number}"

for name in [ "guard-04"; "guard-29"; "guard-34"; "guard-10"; "guard-33" ] do
    for story, number, kind, asked, fight in rows do
        if story.Contains name then
            let begun = if fight then "a fight began" else ""
            printfn $"{name} p{number} {kind} asked {asked} {begun}"
