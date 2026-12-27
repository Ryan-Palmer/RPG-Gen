// #500: chains of failed looks. How many failed looks follow another failed look at the same place, and what stood ready? No model.
//   dotnet fsi spikes/won-looks-500/again.fsx <first run name> [show]
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs
let isLook kind = List.contains kind [ SkillCheck Perception; SkillCheck Investigation; SkillCheck Survival ]

let looks (world: World) (page: Page) =
    page.Rolls
    |> List.choose (function
        | Checked(who, kind, _, _, won) when isLook kind && List.contains who world.Party -> Some won
        | _ -> None)

type Row =
    { Story: string
      Page: int
      Lost: int
      IsAgain: bool
      Danger: bool
      Clue: string option
      Input: string }

let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let name = Path.GetFileName folder
          let file = Path.Combine(folder, "pages.jsonl")

          if String.CompareOrdinal(name, args[1]) >= 0 && Char.IsDigit name[0] && File.Exists file
             && (args.Length < 3 || name.Contains "rehearsal") then
              yield! Images.readSet file |> Result.defaultValue [] |> List.map (fun (scenario, story, pages) -> $"{name} {scenario} s{story}", pages) ]

let read =
    [ for story, pages in stories do
          match (try Some(Pacing.worldsOf pages) with _ -> None) with
          | None -> ()
          | Some worlds ->
              let look number =
                  if pages[number].Round.IsSome || worlds[number - 1].Combat.IsSome then [] else looks worlds[number - 1] pages[number]

              // A page whose looks all failed. The rule takes a second look at the same place within two pages, and then
              // starts afresh: `before` is the page of the failed look that still counts.
              let step (before: int option, rows) number =
                  let world = worlds[number - 1]
                  let rolled = look number

                  let isAgain =
                      before
                      |> Option.exists (fun earlier ->
                          number - earlier <= 2 && worlds[earlier - 1].PartyLocation = world.PartyLocation)

                  let danger =
                      world.Characters.Values
                      |> Seq.exists (fun person ->
                          person.Location = world.PartyLocation && person.Attitude = Hostile && person.Life <> Dead)

                  let allLost = not rolled.IsEmpty && List.forall not rolled

                  let next =
                      if rolled.IsEmpty then before
                      elif allLost && not (isAgain && not danger) then Some number
                      else None

                  let row =
                      { Story = story
                        Page = number
                        Lost = rolled |> List.filter not |> List.length
                        IsAgain = isAgain
                        Danger = danger
                        Clue = Notebook.cluesOnOffer world number |> List.tryHead |> Option.map (fun (_, clue) -> clue.Text)
                        Input = pages[number].Input }

                  next, (if rolled.IsEmpty then rows else (row, allLost) :: rows)

              yield! ((None, []), [ 1 .. pages.Length - 1 ]) ||> List.fold step |> snd |> List.rev ]

let count test = read |> List.filter test |> List.length
printfn $"{stories.Length} stories; pages with a look {read.Length}, all looks lost {count snd}"
printfn $"   of those a second look, no enemy there: {count (fun (row, lost) -> lost && row.IsAgain && not row.Danger)}, an enemy there {count (fun (row, lost) -> lost && row.IsAgain && row.Danger)}"
printfn $"   and with a clue ready: {count (fun (row, lost) -> lost && row.IsAgain && not row.Danger && row.Clue.IsSome)}"
printfn $"   mixed pages: a won and a lost look {count (fun (row, lost) -> not lost && row.Lost > 0)}"
printfn $"   all lost, a clue ready {count (fun (row, lost) -> lost && row.Clue.IsSome)}"

if args.Length > 2 then
    for row, lost in read do
        if lost then
            printfn $"{row.Story.Substring 16} p{row.Page} again {row.IsAgain} danger {row.Danger} clue {row.Clue}"

// #382 holds a clue back only on a page where a look failed and the party won nothing at all.
let held =
    [ for story, pages in stories do
          match (try Some(Pacing.worldsOf pages) with _ -> None) with
          | None -> ()
          | Some worlds ->
              for number in 1 .. pages.Length - 1 do
                  let world = worlds[number - 1]
                  let rolled = looks world pages[number]

                  if pages[number].Round.IsNone && world.Combat.IsNone && not rolled.IsEmpty && List.forall not rolled
                     && not (Notebook.cluesOnOffer world number).IsEmpty then
                      Denials.foundNothing world pages[number].Rolls ]

printfn $"   all looks lost and a clue ready {held.Length}: held back by #382 {held |> List.filter id |> List.length}, another roll was won {held |> List.filter not |> List.length}"
