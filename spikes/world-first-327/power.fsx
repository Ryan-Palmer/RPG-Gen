// #327 offline: how strong the experiment is. Model: a plan is its world's usual story with chance p (p varies by world),
// else a story of its own. A world's plans are sorted into stories by a reader who puts a plan wrongly 10% of the time.
// Score: the share of a world's plan pairs that are the same story, averaged over the worlds.
// Usage: dotnet fsi spikes/world-first-327/power.fsx
open System
let rng = Random 327
let normal () = sqrt (-2.0 * log (1.0 - rng.NextDouble())) * cos (2.0 * Math.PI * rng.NextDouble())
let world plans p =
    let usual = Array.init plans (fun _ -> let is = rng.NextDouble() < p in if rng.NextDouble() < 0.1 then not is else is) |> Array.filter id |> Array.length
    float (usual * (usual - 1)) / float (plans * (plans - 1))
let run worlds plans head next =
    let shift = Array.init worlds (fun _ -> 0.1 * normal ())
    let arm p = shift |> Array.averageBy (fun by -> world plans (Math.Clamp(p + by, 0.0, 1.0)))
    arm head - arm next
for worlds, plans in [ 6, 4; 6, 8 ] do
    for head, next in [ 0.85, 0.85; 0.85, 0.7; 0.85, 0.55; 0.85, 0.4 ] do
        let falls = Array.init 20000 (fun _ -> run worlds plans head next)
        let passes mark = 100.0 * float (falls |> Array.filter (fun fall -> fall >= mark) |> Array.length) / 20000.0
        printfn $"{worlds} worlds x {plans}: usual story {head:F2} -> {next:F2}, mean fall {100.0 * Array.average falls:F0} points; a mark of 15 passes {passes 0.15:F0}%%, 20 {passes 0.2:F0}%%, 25 {passes 0.25:F0}%%"
