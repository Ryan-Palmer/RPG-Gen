// #509: the strike question on one line of the rehearsal (compass-long, seed 1, page 4: a hero draws a sword to block a man's path).
// One question, asked in the second order too when the first says no blow. Usage, after a build and through the queue: dotnet fsi silas.fsx
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Heard() =
    inherit DelegatingHandler(new SocketsHttpHandler())
    override this.SendAsync(request, ct) =
        let send = base.SendAsync(request, ct)
        task {
            let! response = send
            let! body = response.Content.ReadAsStringAsync ct
            printfn "%s" body
            return response
        }

match Images.readSet "I:/Repos/RPGGen/evals/runs/20261225-160514-rehearsal-compass/pages.jsonl" with
| Error error -> failwithf "%A" error
| Ok stories ->
    let pages = stories |> List.pick (fun (_, seed, pages) -> if seed = 1 then Some pages else None)
    let page = pages |> List.find (fun page -> page.Number = 4)
    let world = pages |> List.filter (fun page -> page.Number < 4) |> Evolve.ofPages
    let act = page.Interpreted.Value.Answer |> List.find _.Kind.IsAttack
    let engine = Shared.create (new HttpClient(new Heard())) Llm.defaults
    let settled, _ = (SideQuestions.askStrike engine world page.Input act CancellationToken.None).Result
    printfn "words: %s\nplan: %A\nsettled: %A" page.Input act.Kind settled
