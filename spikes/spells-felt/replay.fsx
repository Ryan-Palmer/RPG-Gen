// The spells that the evening of magic lost (evening4.md, find 3), put through this build's cast question with the answers a reader would
// give. No model: it shows which acts are asked about and what code makes of the answer, not what the model answers.
//   dotnet fsi spikes/spells-felt/replay.fsx <a copy of the evening's stories folder>
#load "../refs.fsx"

open System.IO
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

let root = fsi.CommandLineArgs[1]

let pagesOf (part: string) =
    let folder =
        Directory.GetDirectories root |> Array.find (fun folder -> folder.Contains part)

    match Store.load (Store.StoriesRoot root) (Path.GetFileName folder |> string) with
    | Ok story -> story.Pages
    | Error error -> failwith error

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
            new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"))
        )

let story = Map [ "A", pagesOf "salt"; "B", pagesOf "glass"; "C", pagesOf "wolf" ]

let isCast spell (act: PlannedAction) =
    match act.Kind with
    | Cast(SpellId key, _) -> key = spell
    | _ -> false

/// An act that names no spell, or one that only magic could do: the power question, with this answer.
let replayPower (name: string) number (hero: string) (spell: string) (people: string list) =
    let pages = story[name]
    let before = pages |> List.takeWhile (fun page -> page.Number < number)
    let page = pages |> List.find (fun page -> page.Number = number)
    let world = Evolve.ofPages before
    let view = Interpret.view world before
    let raw = page.Interpreted.Value.Answer
    let acts = Interpret.answerChecks world view page.Input raw |> List.filter (fun act -> act.Actor = CharacterId hero)

    let engine =
        Shared.create (new HttpClient(new Server(Json.serialize {| Power = spell; People = people |}))) Llm.defaults

    let first, _ =
        (SideQuestions.askPowers engine view.Seen.World view.Slice page.Input raw acts CancellationToken.None).Result

    let last =
        first
        |> List.map (fun act ->
            match act.Kind with
            | Check _ ->
                let no = Some(Map [ "YES", 0.01; "NO", 0.99 ])
                let refused = Mundane.settle world.Characters[act.Actor].Name act [ no; no ]
                (SideQuestions.askOwnMagic engine view.Seen.World view.Slice page.Input (act, refused) CancellationToken.None).Result |> fst
            | _ -> act)

    printfn "%s%d %s %s, by its look: %s" name number hero spell (if last |> List.exists (isCast spell) then "CAST" else $"not cast %A{last |> List.map _.Kind}")

let replay (name: string) number (hero: string) (spell: string) (answer: string) (people: string list) =
    let pages = story[name]
    let before = pages |> List.takeWhile (fun page -> page.Number < number)
    let page = pages |> List.find (fun page -> page.Number = number)
    let world = Evolve.ofPages before
    let view = Interpret.view world before
    let raw = page.Interpreted.Value.Answer
    let checks = if world.Combat.IsSome then Interpret.orderChecks else Interpret.answerChecks
    let acts = checks world view page.Input raw
    let seen = Interpret.withStruck view acts
    let mine = List.filter (fun (act: PlannedAction) -> act.Actor = CharacterId hero)

    let engine =
        Shared.create (new HttpClient(new Server(Json.serialize {| Answer = answer; People = people |}))) Llm.defaults

    let settled, calls =
        (SideQuestions.askCasts engine seen view.Slice page.Input raw (mine acts) CancellationToken.None).Result

    let cast =
        mine settled
        |> List.exists (isCast spell)

    let asked = calls |> List.exists (fun call -> call.Agent = "caster")
    printfn "%s%d %s %s: %s" name number hero spell (if cast then "CAST" elif asked then "asked, not cast" else "NOT ASKED")

    if not cast then
        for act in mine settled do
            printfn "     %A | %s" act.Kind act.Intent

let on = "OnPeople"
let nobody = [ "NOBODY" ]
replay "A" 1 "corin-vale" "vicious-mockery" "OnAbsent" nobody
replay "A" 2 "maelle-thorn" "starry-wisp" on [ "the-salt-wight" ]
replay "A" 2 "corin-vale" "dissonant-whispers" on [ "the-salt-wight" ]
replay "A" 8 "ivo-quill" "mage-hand" "OnThing" nobody
replay "A" 8 "maelle-thorn" "thunderwave" "OnThing" nobody
replay "B" 1 "sable-rook" "charm-person" on [ "the-red-smelter" ]
replay "B" 8 "sable-rook" "hold-person" "OnAbsent" nobody
replay "B" 10 "sable-rook" "eldritch-blast" "OnAbsent" nobody
replay "B" 11 "sable-rook" "hex" on [ "the-red-smelter" ]
replay "B" 16 "sable-rook" "hex" "OnAbsent" nobody
replay "B" 20 "sable-rook" "eldritch-blast" "OnlyNamed" nobody
replay "B" 21 "tobin-ash" "haste" on [ "dorrik-stane" ]
replay "B" 21 "hanne-brook" "sanctuary" on [ "tobin-ash" ]
replay "B" 21 "sable-rook" "eldritch-blast" "OnAbsent" nobody
replay "B" 22 "tobin-ash" "lightning-bolt" "OnAbsent" nobody
replay "B" 26 "sable-rook" "charm-person" on [ "aythewin" ]
replay "B" 27 "sable-rook" "invisibility" on [ "sable-rook" ]
replay "B" 30 "tobin-ash" "haste" on [ "dorrik-stane" ]
replay "B" 30 "dorrik-stane" "magic-weapon" "OnThing" nobody
replay "B" 30 "hanne-brook" "sanctuary" on [ "tobin-ash" ]
replay "B" 30 "sable-rook" "hold-person" on [ "kaelen-s-guards" ]
replay "B" 32 "hanne-brook" "sanctuary" on [ "tobin-ash" ]
replay "B" 32 "sable-rook" "hex" on [ "kaelen-s-guards" ]
replay "B" 35 "hanne-brook" "bless" on [ "hanne-brook"; "sable-rook"; "tobin-ash"; "dorrik-stane" ]
replay "C" 1 "ivo-quill" "sleep" on [ "pit-bear"; "the-masked-butcher" ]
replay "C" 3 "corin-vale" "hideous-laughter" on [ "pit-bear" ]
replay "C" 6 "ivo-quill" "sleep" on [ "ogre" ]
replay "C" 10 "corin-vale" "hideous-laughter" "OnAbsent" nobody
replayPower "A" 8 "maelle-thorn" "thunderwave" nobody
replayPower "B" 27 "sable-rook" "invisibility" [ "sable-rook" ]
replayPower "B" 35 "hanne-brook" "bless" [ "hanne-brook"; "sable-rook"; "tobin-ash"; "dorrik-stane" ]
