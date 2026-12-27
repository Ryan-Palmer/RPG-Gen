// #380, for step S: on how many looks is there a proof to be found, and on how many nothing? Saved runs, no model.
//   dotnet fsi spikes/earned-shown/looks.fsx <first day>
// Plays the rule over the saved pages: a truth waits from the page after it was earned; a look that no roll failed, with nobody
// there who could talk, finds one (the newest), and then it is told. Every waiting truth is taken to have a proof: the most
// there can be.
#load "../earned-507/rows.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let lookWords =
    Regex(@"\b(look|search|examin|inspect|stud(y|ies)|read|check|investigat|scan|survey|peer|open|sift|trace)\w*", RegexOptions.IgnoreCase)

type Look =
    | Won
    | NoDice
    | Failed

let lookOn (world: World) (page: Page) =
    let rolled =
        page.Rolls
        |> List.choose (function
            | Checked(who, (SkillCheck Perception | SkillCheck Investigation), _, _, success) when List.contains who world.Party ->
                Some success
            | _ -> None)

    let free =
        page.Actions
        |> List.exists (fun action ->
            List.contains action.Actor world.Party
            && lookWords.IsMatch action.Intent
            && (match action.Kind with
                | NoRoll _ -> true
                | _ -> false))

    if List.contains true rolled then Some Won
    elif not rolled.IsEmpty then Some Failed
    elif free then Some NoDice
    else None

let rows =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let name = Path.GetFileName folder
          let file = Path.Combine(folder, "pages.jsonl")

          if String.CompareOrdinal(name, fsi.CommandLineArgs[1]) >= 0 && Char.IsDigit name[0] && File.Exists file then
              for _, _, pages in Images.readSet file |> Result.defaultValue [] do
                  match (try Some(Pacing.worldsOf pages) with _ -> None) with
                  | None -> ()
                  | Some worlds ->
                      let secrets = (List.last worlds).Notebook.Secrets
                      let leads = (List.last worlds).Arc |> Option.map (_.Beats >> List.map _.Lead) |> Option.defaultValue []
                      let earned = secrets |> List.filter (fun secret -> secret.EarnedOn.IsSome && not (List.contains secret.Truth leads))

                      let looks =
                          [ for number in 1 .. pages.Length - 1 do
                                if pages[number].Round.IsNone && worlds[number - 1].Combat.IsNone then
                                    match lookOn worlds[number - 1] pages[number] with
                                    | Some look ->
                                        let players = PlayersView.world (List.truncate number pages) worlds[number - 1]
                                        number, look, (Asked.company players).IsEmpty
                                    | None -> () ]

                      let found =
                          ((Set.empty, []), looks)
                          ||> List.fold (fun (told, rows) (number, look, isAlone) ->
                              let waiting =
                                  earned
                                  |> List.filter (fun secret -> secret.EarnedOn.Value < number && not (Set.contains secret.Truth told))

                              match List.tryLast waiting with
                              | Some secret when isAlone && look <> Failed -> Set.add secret.Truth told, (look, isAlone, true) :: rows
                              | _ -> told, (look, isAlone, false) :: rows)
                          |> snd

                      yield! found ]

let count test = rows |> List.filter test |> List.length
printfn $"looks outside a fight: {rows.Length}; failed {count (fun (look, _, _) -> look = Failed)}"

for look in [ Won; NoDice ] do
    let of' test = count (fun (kind, alone, found) -> kind = look && test alone found)
    printfn $"{look}: {of' (fun _ _ -> true)}; somebody there {of' (fun alone _ -> not alone)}; nobody there, a proof to be found {of' (fun _ found -> found)}, nothing {of' (fun alone found -> alone && not found)}"
