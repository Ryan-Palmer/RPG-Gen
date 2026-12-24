// #317: every act that the Interpreter itself wrote as a party member's attack outside a fight, in saved story runs since a
// date, and what became of it. One line for each act: run, story, page, actor, how it ended, intent, the player's words.
// Then, on stderr, totals and the fights that began on a page with no such act. No model.
// Usage: dotnet fsi spikes/ready-317/attacks.fsx <runs folder> <yyyyMMdd>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let folder, since = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let ended (page: Page) (raw: PlannedAction) =
    let began = page.Events |> List.exists _.IsFightBegan

    match page.Actions |> List.tryFind (fun action -> action.Actor = raw.Actor && (action.Intent = raw.Intent || action.Kind = NoRoll AttackChoice.NoBlowReason)) with
    | Some action when action.Kind = NoRoll AttackChoice.NoBlowReason -> "taken"
    | None -> "dropped"
    | Some action ->
        match action.Kind with
        | Attack _ when began -> "fight"
        | Attack _ -> "attack, no fight"
        | Impossible reason when reason.StartsWith "no attack is made: nobody here" -> "refused: nobody"
        | Impossible _ -> "refused: other"
        | Check(reason, _, _, _, _) when reason = AttackChoice.ThingReason -> "thing"
        | Check _ -> "check"
        | NoRoll _ -> "no roll"
        | _ -> "other"

let rows =
    [ for run in Directory.GetDirectories folder |> Array.sort do
          let name = Path.GetFileName run |> string
          let path = Path.Combine(run, "pages.jsonl")

          if name >= since && File.Exists path then
              match Images.readSet path with
              | Error error -> eprintfn "%s: %s" name (error.ToString().Split('\n')[0])
              | Ok stories ->
                  for story, seed, pages in stories do
                      let party = (Evolve.ofPages pages).Party

                      for page in pages |> List.filter (fun page -> page.Number > 0) do
                          let began = page.Events |> List.exists _.IsFightBegan

                          if page.Round.IsNone || page.Round = Some 1 then
                              let raw =
                                  page.Interpreted
                                  |> Option.map _.Answer
                                  |> Option.map (List.filter (fun act -> act.Kind.IsAttack && List.contains act.Actor party))

                              name, $"{story}/{seed}", page, began, raw ]

for run, story, page, _, raw in rows do
    for act in raw |> Option.defaultValue [] do
        [ run; story; string page.Number; Id.character act.Actor; ended page act; act.Intent.ReplaceLineEndings " "; page.Input.ReplaceLineEndings " " ]
        |> String.concat "\t"
        |> printfn "%s"

eprintfn "%d pages outside a fight or starting one; %d keep the raw answer" rows.Length (rows |> List.filter (fun (_, _, _, _, raw) -> raw.IsSome) |> List.length)
eprintfn "fights begun: %d; with a raw party attack %d" (rows |> List.filter (fun (_, _, _, began, _) -> began) |> List.length) (rows |> List.filter (fun (_, _, _, began, raw) -> began && raw |> Option.exists (List.isEmpty >> not)) |> List.length)

for run, story, page, began, raw in rows do
    if began && raw = Some [] then
        let kinds = page.Actions |> List.map (fun act -> $"%A{act.Kind}".Split('\n')[0]) |> String.concat " | "
        eprintfn "NO-RAW\t%s\t%s\t%d\t%s\t%s" run story page.Number kinds (page.Input.ReplaceLineEndings " ")

// Whose doing: the raw attack's target against the target played, for acts that ended in a fight.
for run, story, page, began, raw in rows do
    for act in raw |> Option.defaultValue [] do
        match act.Kind, page.Actions |> List.tryFind (fun action -> action.Actor = act.Actor && action.Intent = act.Intent) |> Option.map _.Kind with
        | Attack(asked, _), Some(Attack(played, _)) when began ->
            let how = if asked = played then "same" elif asked = act.Actor then "was the hero" else "moved"
            eprintfn "TARGET\t%s\t%s\t%s\t%s" how (Id.character act.Actor) (page.Input.ReplaceLineEndings " ") run
        | _ -> ()
