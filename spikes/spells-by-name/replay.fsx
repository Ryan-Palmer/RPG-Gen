// The pages of the second evening on which a spell was lost, put through this build's cast question with the answers a reader would give.
// No model: what the model itself answers is not tested here.
//   dotnet fsi spikes/spells-by-name/replay.fsx <story A> <story B> <story C, of the third evening>
#load "../refs.fsx"

open System.IO
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

/// The whole story as the app loads it: the plot step and the counter are in other files than the pages. Give a copy of the folder.
let pagesOf (folder: string) =
    match
        Store.load (Store.StoriesRoot(Path.GetDirectoryName folder |> string)) (Path.GetFileName folder |> string)
    with
    | Ok story -> story.Pages
    | Error error -> failwith error

let storyA, storyB = pagesOf fsi.CommandLineArgs[1], pagesOf fsi.CommandLineArgs[2]

type Server(reply: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) =
        let body =
            Json.serialize
                {| id = "cast"
                   ``object`` = "chat.completion"
                   created = 0
                   model = Llm.defaults.Model
                   choices =
                    [ {| index = 0
                         finish_reason = "stop"
                         message =
                          {| role = "assistant"
                             content = reply |} |} ] |}

        Task.FromResult(
            new HttpResponseMessage(
                HttpStatusCode.OK,
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
            )
        )



let replayOf (hero: string) name (pages: Page list) number (answer: string) (people: string list) =
    let pell = CharacterId hero
    let before = pages |> List.takeWhile (fun page -> page.Number < number)
    let page = pages |> List.find (fun page -> page.Number = number)
    let world = Evolve.ofPages before
    let view = Interpret.view world before
    let raw = page.Interpreted.Value.Answer
    let checks = if world.Combat.IsSome then Interpret.orderChecks else Interpret.answerChecks
    let checkedActs = checks world view page.Input raw

    let seen = Interpret.withStruck view checkedActs
    let reply = Json.serialize {| Answer = answer; People = people |}
    let engine = Shared.create (new HttpClient(new Server(reply))) Llm.defaults

    let settled, calls =
        (SideQuestions.askCasts engine seen view.Slice page.Input raw checkedActs CancellationToken.None).Result

    let kinds acts = acts |> List.filter (fun act -> act.Actor = pell) |> List.map _.Kind
    let asked = calls |> List.filter (fun call -> call.Agent = "caster") |> List.length

    printfn
        "%s%d, answered %s %A (%d calls)\n  was  %A\n  now  %A"
        name
        number
        answer
        people
        asked
        (kinds raw)
        (kinds settled)

    let drawn = Combat.drawnIn 7UL number before world settled

    let played =
        Mechanics.run (Rng.seeded 7UL) (Evolve.fold world drawn) (settled |> List.filter (fun act -> act.Actor = pell))

    printfn
        "  dice %A\n  slots %A -> %A"
        played.Rolls
        (world.Characters[pell].Resources |> Map.map (fun _ uses -> uses.Current))
        (played.World.Characters[pell].Resources |> Map.map (fun _ uses -> uses.Current))

let replay name = replayOf "pell-quillon" name
let storyC = pagesOf fsi.CommandLineArgs[3]
replayOf "fenn" "C" storyC 49 "OnPeople" [ "gondola-marauder" ]
printfn "  in a fight: %b" (Evolve.ofPages (List.truncate 49 storyC)).Combat.IsSome
replay "A" storyA 10 "OnlyNamed" [ "NOBODY" ]
replay "A" storyA 12 "OnPeople" [ "fleeing-bandit" ]
replay "A" storyA 13 "OnPeople" [ "shadowy-bandit" ]
replay "A" storyA 20 "OnPeople" [ "bandit-thug"; "shadowy-bandit-2" ]
replay "A" storyA 20 "OnPeople" [ "bandit-thug"; "shadowy-bandit"; "shadowy-bandit-2" ]
replay "A" storyA 32 "OnPeople" [ "ogre" ]
replay "B" storyB 19 "OnAbsent" [ "NOBODY" ]
replay "B" storyB 19 "OnThing" [ "NOBODY" ]
replay "B" storyB 20 "OnPeople" [ "goblin-raider-2" ]
replay "B" storyB 20 "OnAbsent" [ "NOBODY" ]

let fifth = storyA |> List.find (fun page -> page.Number = 5)
let kept, dropped = Rulings.dropUncast fifth.Events fifth.Actions fifth.Requested
printfn "A5: kept %A\n  dropped %A" kept dropped
