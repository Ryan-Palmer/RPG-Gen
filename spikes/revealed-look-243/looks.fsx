// #243, offline: every look a story run wrote for what the DM's arc made, beside its secret lines, for reading by
// hand. No model. For each story: each LookWritten (written by the model, or built by Core from the naming sentence
// after three refusals) and LookRefused, with the entity's kind and name, its secret lines (the cast entry's role and
// aim, a person's Concept), the page words that named it, and the look. Then what the arc made, a page named and still
// wears its plain look at the story's end (PlayersView.plain).
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/revealed-look-243/looks.fsx <run folder>
#load "../refs.fsx"

open System
open RPGGen.Core
open RPGGen.Eval

let folder = fsi.CommandLineArgs[1]

let nameOf (world: World) (entity: EntityRef) =
    match entity with
    | EntityRef.Character id -> world.Characters.TryFind id |> Option.map (fun character -> $"person {character.Name}")
    | EntityRef.Location id -> world.Locations.TryFind id |> Option.map (fun location -> $"place {location.Name}")
    | EntityRef.Item id -> world.Items.TryFind id |> Option.map (fun item -> $"thing {item.Name}")
    | EntityRef.Quest _ -> None
    |> Option.defaultValue (string entity)

let secretsOf (world: World) (entity: EntityRef) =
    let cast =
        world.Arc
        |> Option.map _.Cast
        |> Option.defaultValue []
        |> List.filter (fun entry -> entry.Bound |> Option.exists (fun (bound, _) -> bound = entity))
        |> List.collect (fun entry -> entry.Role :: Option.toList entry.Wants)

    let concept =
        match entity with
        | EntityRef.Character id -> world.Characters.TryFind id |> Option.map _.Concept |> Option.toList
        | _ -> []

    cast @ concept |> List.distinct

/// What one look event was.
type Kind =
    | Written
    | Built
    | Refused

/// The look events of one story, each with its kind and the lines to print.
let looksOf (pages: Page list) =
    let final = Evolve.ofPages pages

    [ for index, page in List.indexed pages do
          let before = pages |> List.take (index + 1)

          for event in page.Arced |> Option.defaultValue [] do
              match event with
              | LookWritten(target, visual, description) ->
                  let words =
                      PlayersView.lookAsk before final target |> Option.map _.Words |> Option.defaultValue []

                  let kind = if words |> List.exists (fun text -> text.Contains visual) then Built else Written

                  yield
                      kind,
                      [ yield $"p{page.Number} {kind} {nameOf final target}"
                        for secret in secretsOf final target -> $"  secret: {secret}"
                        for text in words -> $"  named:  {text}"
                        yield $"  look:   {visual}"
                        if description <> visual then
                            yield $"  description kept: {description}" ]
              | LookRefused(target, reason) -> yield Refused, [ $"p{page.Number} REFUSED {nameOf final target}: {reason}" ]
              | _ -> () ]

match Images.readSet (IO.Path.Combine(folder, "pages.jsonl")) with
| Error error -> eprintfn "%s" error
| Ok stories ->
    let all =
        stories
        |> List.collect (fun (scenario, seed, pages) ->
            let final = Evolve.ofPages pages
            printfn "\n=== %s s%d (%d pages) ===" scenario seed pages.Length
            let looks = looksOf pages

            for _, lines in looks do
                printfn "\n%s" (String.concat "\n" lines)

            for entity in PlayersView.plain pages final do
                printfn "\nSTILL PLAIN at the end: %s" (nameOf final entity)

            looks |> List.map fst)

    let count kind = all |> List.filter ((=) kind) |> List.length
    printfn "\nlooks written by the model %d, built by Core %d, refused %d" (count Written) (count Built) (count Refused)
