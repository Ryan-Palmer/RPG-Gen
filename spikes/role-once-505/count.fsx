// #505, no model: the saved orders that make somebody or rewrite how they look, decided again by this build, each in the world its
// page began with (or, for somebody the page made, ended with). Which looks still say a secret role, and is anything refused?
// The count behind the design (cleaning when written against cleaning by each reader) is this file at commit 81a088aa.
//   dotnet fsi spikes/role-once-505/count.fsx <first run>
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core

let first = fsi.CommandLineArgs[1]

let context: Decide.Context =
    { Rng = Rng.seeded 1UL
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let roleOf (world: World) name = StoryArc.castNamed world name |> Option.map _.Role

let decided =
    [ for run, story in Saved.stories "I:/Repos/RPGGen/evals/runs" do
          if String.CompareOrdinal(run, first) >= 0 then
              for turn in Saved.turns (run, story) do
                  for op in turn.Page.Requested do
                      match op with
                      | CreateCharacter spec when (roleOf turn.Before spec.Name).IsSome ->
                          let role = (roleOf turn.Before spec.Name).Value
                          let home = turn.Before.PartyLocation

                          match Decide.newNpc turn.Before spec home (CharacterId "made-again") |> List.head with
                          | CharacterCreated person ->
                              let dmHas = StoryArc.repeats role person.Concept || not (StoryArc.repeats role spec.Description)
                              spec.Name, role, spec.Description, Some person.Description, person.Visual, dmHas
                          | _ -> ()
                      | UpdateDescription(EntityRef.Character id, text) ->
                          let world = if turn.Before.Characters.ContainsKey id then turn.Before else turn.After

                          match world.Characters.TryFind id with
                          | Some person when (roleOf world person.Name).IsSome ->
                              let _, events, refused = Decide.applyOps context world [ op ]
                              if not refused.IsEmpty then printfn $"REFUSED {person.Name}: {refused.Head.Errors}"

                              let look =
                                  events
                                  |> List.tryPick (function
                                      | DescriptionUpdated(_, look) -> Some look
                                      | _ -> None)

                              person.Name, (roleOf world person.Name).Value, text, look, person.Visual, true
                          | _ -> ()
                      | _ -> () ]
    |> List.distinctBy (fun (name, _, text, _, _, _) -> name, text)

let said = decided |> List.filter (fun (_, role, text, _, _, _) -> StoryArc.repeats role text)
let still = said |> List.filter (fun (_, role, _, look, _, _) -> look |> Option.exists (StoryArc.repeats role))
let changed = decided |> List.filter (fun (_, _, text, look, _, _) -> look <> Some text)
printfn $"{decided.Length} different orders about one of the cast; {said.Length} say the role; {still.Length} still do; {changed.Length} changed"
printfn $"the DM's side has lost the role: {decided |> List.filter (fun (_, _, _, _, _, dmHas) -> not dmHas) |> List.length}"

for name, role, text, look, visual, _ in still do
    let picture = if look = Some visual then "the picture's look" else "short role"
    printfn $"still, {picture}: [{name}] {look.Value} (role: {role})"

printfn "\nchanged to something else than the picture's look:"

for name, _, text, look, visual, _ in changed do
    if look <> Some visual then printfn $"[{name}] {text}\n   -> {look}"

printfn "\nchanged though the text does not say the role:"
for name, role, text, look, _, _ in changed do
    if not (StoryArc.repeats role text) then printfn $"[{name}] {text}\n   -> {look}"
