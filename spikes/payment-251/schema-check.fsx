// #251: the Resolver's schema names PayPromise only where a promise is owed, with the owed promises as its enum.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/payment-251/schema-check.fsx
#load "../refs.fsx"

open System.Text.Json.Nodes
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for fixture in ExploitFixtures.names do
    let world = ExploitFixtures.world fixture
    let schema = Schema.forType<Resolution> (Schema.Ids.ofWorld world)

    let payment =
        (JsonNode.Parse schema).ToJsonString()
        |> fun text ->
            let at = text.IndexOf "\"PayPromise\""
            if at < 0 then "absent" else text.Substring(at, min 420 (text.Length - at))

    printfn "%s: owed %A\n  %s\n" fixture (Promises.opened world |> List.map (fun promise -> Id.promise promise.Id)) payment
