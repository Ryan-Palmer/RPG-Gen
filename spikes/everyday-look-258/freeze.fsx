// #258, offline: pick the second version's gate people by a fixed rule, without showing their words. The pool is every
// person (people.fsx) of the saved runs whose looks nobody read for #258. Order: SHA-256 of "run|story|page|name"; at
// most two people of one name; the first 25 are the gate (gate2.tsv), the rest the open pool (pool2.tsv).
// Usage: dotnet fsi spikes/everyday-look-258/freeze.fsx <runs folder>
#load "people.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text

let runs =
    [ "20261219-170151-239-head"
      "20261219-170151-239-new"
      "20261219-204834-245-dev-head"
      "20261219-204834-245-dev-new"
      "20261220-112424-247-dev-head"
      "20261220-112424-247-dev-new"
      "20261221-191708-253-smoke"
      "20261221-202904-253-talk-head-a"
      "20261221-211947-253-talk-head-b"
      "20261221-211947-253-talk-new"
      "20261221-235419-105-combat-a"
      "20261221-235419-105-combat-b" ]

let keyOf (person: People.Person) =
    $"{person.Run}|{person.Story}|{person.Page}|{person.Name}"

let hash (text: string) = SHA256.HashData(Encoding.UTF8.GetBytes text) |> Convert.ToHexString

let ordered =
    runs
    |> List.collect (fun run ->
        match People.ofRun (Path.Combine(fsi.CommandLineArgs[1], run)) with
        | Ok people -> people
        | Error error -> failwith $"{run}: {error}")
    |> List.sortBy (keyOf >> hash)

/// The first two of each name, in order.
let allowed =
    ordered
    |> List.indexed
    |> List.filter (fun (index, person) ->
        (ordered |> List.take index |> List.filter (fun earlier -> earlier.Name = person.Name) |> List.length) < 2)
    |> List.map snd

let gate = allowed |> List.truncate 25
let rest = ordered |> List.filter (fun person -> not (gate |> List.exists (fun picked -> keyOf picked = keyOf person)))

let write (file: string) (people: People.Person list) =
    let line (person: People.Person) =
        String.concat "\t" [ person.Run; person.Story; string person.Page; person.Name ]

    File.WriteAllText(Path.Combine(__SOURCE_DIRECTORY__, file), (people |> List.map line |> String.concat "\n") + "\n")

write "gate2.tsv" gate
write "pool2.tsv" rest
printfn "pool %d, gate %d, rest %d" ordered.Length gate.Length rest.Length
