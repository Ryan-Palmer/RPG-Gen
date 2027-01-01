/// Section 10 of docs/design/deed-turns.md: the deed question before an act's great moment, asked about saved acts. Gemma, one lane. It prints
/// words of the stories: send its output to .run/.
/// dotnet fsi spikes/deed-turns/before.fsx pages <stories folder> [<story>,...]       every won act of the window (10a)
/// dotnet fsi spikes/deed-turns/before.fsx lines <stories folder> <out of lead.fsx forks>,...   those lines' acts, whatever their dice (10b)
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1
let root = Store.StoriesRoot(Path.GetFullPath args[1])
let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults

let load id =
    match Store.load root id with
    | Ok saved -> saved.Pages
    | Error error -> failwithf "%s: %s" id error

/// The act in play, and whether it is the last.
let playing (world: World) =
    world.Arc
    |> Option.filter (fun arc -> arc.Closed.IsNone && not (StoryArc.fromFile arc))
    |> Option.bind (fun arc -> StoryArc.current arc |> Option.map (fun act -> arc, act, arc.Acts |> List.forall (fun other -> other.Number <= act.Number)))

let moment (arc: Arc, act: Act, isLast: bool) : DeedPrompts.Moment =
    let owner = act.Front.Owner |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.map _.Name

    { What = ""
      Danger = $"{owner |> Option.defaultValue act.Front.Name}, who wants: {act.Front.Wants}"
      Settles = Some(if isLast then arc.Ending else act.Question) }

let isOpen (world: World) =
    playing world
    |> Option.filter (fun (arc, act, isLast) ->
        let told = StoryArc.reachedNodes act.Number arc
        act.Detailed && world.Combat.IsNone && (Deeds.facing world).IsNone && told >= (if isLast then StoryArc.nodesForTurn world act else 1))

let ask (world: World) moment input (action: PlannedAction) =
    let name = World.tryCharacter action.Actor world |> Option.map _.Name |> Option.defaultValue "somebody"
    let odds, _ = (SideQuestions.askDeed engine moment input name action.Intent CancellationToken.None).Result
    let yes = odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue 0.0)
    yes, Deeds.isDeed true odds

match args[0] with
| "pages" ->
    let ids = if args.Length > 2 then args[2].Split ',' else Directory.GetDirectories(Path.GetFullPath args[1]) |> Array.map Path.GetFileName

    for id in ids do
        let pages = load id
        printfn "######## %s, %d pages" id pages.Length

        for page in pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone) do
            let world = Evolve.ofPages (pages |> List.filter (fun other -> other.Number < page.Number))

            match isOpen world with
            | None -> ()
            | Some(arc, act, isLast) ->
                let own (who: CharacterId) =
                    page.Rolls
                    |> List.choose (function
                        | Checked(actor, _, _, _, won) when actor = who -> Some won
                        | Contested(actor, _, _, _, won) when actor = who -> Some won
                        | Attacked(actor, _, _, _, _, hit, _, _) when actor = who -> Some hit
                        | _ -> None)

                let acting = page.Actions |> List.map _.Actor

                for action in page.Actions do
                    let rolled = own action.Actor

                    if
                        List.contains action.Actor world.Party && not action.Kind.IsNoRoll && not rolled.IsEmpty && not (List.contains false rolled)
                        && (Deeds.cameOff action []).IsSome && not (Deeds.isHelping world acting action)
                    then
                        let yes, isDeed = ask world (moment (arc, act, isLast)) page.Input action
                        printfn "p%d act %d %s %A | %s" page.Number act.Number (if isDeed then "ENDS" else "no  ") yes action.Intent
                        if isDeed then printfn "      QUESTION %s\n      DANGER %s wants %s" act.Question act.Front.Name act.Front.Wants
| _ ->
    for file in args[2].Split ',' do
        for line in File.ReadAllLines file do
            let found = Regex.Match(line, @"^== (\w) (\w+) \((\S+)\)")

            if found.Success then
                let pages = load found.Groups[3].Value
                let page = List.last pages
                let world = Evolve.ofPages (List.truncate (pages.Length - 1) pages)
                let asked = moment (playing world).Value

                for action in page.Actions |> List.filter (fun action -> List.contains action.Actor world.Party) do
                    let yes, isDeed = ask world asked page.Input action
                    printfn "%s %-7s %s %A | %s" found.Groups[1].Value found.Groups[2].Value (if isDeed then "ENDS" else "no  ") yes action.Intent
