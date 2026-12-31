// What the writers were given about a saved page: the Resolver's state, what lies there, and the note on its looks. No model.
//   dotnet fsi spikes/there-to-find/request.fsx <stories folder> <story id> <page>,<page>
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs

/// Each act with its rolls, by the actor and in order.
let played (page: Page) =
    let actor =
        function
        | Checked(who, _, _, _, _)
        | Unrolled who
        | Refused(who, _) -> Some who
        | _ -> None

    ((page.Rolls, []), page.Actions)
    ||> List.fold (fun (rolls, done') action ->
        match rolls |> List.tryFindIndex (fun roll -> actor roll = Some action.Actor) with
        | Some index -> List.removeAt index rolls, done' @ [ action, [ rolls[index] ] ]
        | None -> rolls, done' @ [ action, [] ])
    |> snd

match Store.load (Store.StoriesRoot args[1]) args[2] with
| Error why -> printfn "%s" why
| Ok story ->
    for number in args[3].Split ',' |> Array.map int do
        let earlier = story.Pages |> List.takeWhile (fun page -> page.Number < number)
        let page = story.Pages |> List.find (fun page -> page.Number = number)
        let world = Evolve.ofPages earlier

        let mechanics: Mechanics.Outcome =
            { World = world
              Rolls = page.Rolls
              Events = []
              Attacked = Set.empty
              Rested = false
              Played = played page }

        printfn "######## %d %s" number page.Input
        printfn "%s" (Slice.resolversState false world earlier)
        printfn "---- NOTE%s" (OutcomePrompts.note world world mechanics earlier page.Input)
        printfn "---- PLAN%s" (NotebookPrompts.notebookNote world earlier false (Denials.foundNothing world page.Rolls) false)
        printfn "---- PLANNED %A" (World.plannedThings world |> List.map (fun item -> item.Name, item.Holder, item.Description, item.Tags))
        printfn "---- HIDDEN FROM THE PLAYERS %A" ((PlayersView.seen earlier "" world).Unknown)
