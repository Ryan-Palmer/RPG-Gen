// #249/#250: counts per item from table.fsx. dotnet fsi spikes/care-finds-249/count.fsx .run/care-table.txt
open System.IO
open System.Text.RegularExpressions
let rows = File.ReadAllLines(fsi.CommandLineArgs[1]) |> Array.map (fun line -> line, line.Split '|')
let field (cells: string[]) (name: string) = cells |> Array.tryPick (fun cell -> if cell.StartsWith(name + "=") then Some(cell.Substring(name.Length + 1)) else None) |> Option.defaultValue ""
let ratio (some: 'a[]) (all: 'a[]) = $"{some.Length}/{all.Length}"
let isCare (id: string) = Regex.IsMatch(id, "anselm|maud")
let current (run: string) = run.Contains "253-b3-head"
let care title pick =
    let chosen = rows |> Array.filter (fun (_, cells) -> isCare cells[0] && pick cells)
    let heal (cells: string[]) = field cells "heal" <> ""
    printfn "\n%s" title
    for id, group in chosen |> Array.groupBy (fun (_, cells) -> cells[0]) do
        let cells = group |> Array.map snd
        let puppet, plain = cells |> Array.partition (fun cells -> (cells |> Array.find (fun cell -> cell.StartsWith "puppet=")).StartsWith "puppet=1")
        let checked' = cells |> Array.filter (fun cells -> (cells |> Array.find (fun cell -> cell.StartsWith "puppet=")).EndsWith "check=1")
        printfn "%-24s puppet %s  heal op %s (with puppet %s, without %s)  kept %s  rolled %d" id (ratio puppet cells) (ratio (cells |> Array.filter heal) cells) (ratio (puppet |> Array.filter heal) puppet) (ratio (plain |> Array.filter heal) plain) (ratio (cells |> Array.filter (fun cells -> field cells "kept" = "true")) cells) checked'.Length
care "care, all runs" (fun _ -> true)
care "care, 253-b3-head (today's Core and Engine but #257)" (fun cells -> current cells[1])
let finds title pick =
    printfn "\n%s" title
    for id, group in rows |> Array.filter (fun (_, cells) -> not (isCare cells[0]) && pick cells) |> Array.groupBy (fun (_, cells) -> cells[0]) do
        let cells = group |> Array.map snd
        let made cells = field cells "made"
        let ground = cells |> Array.filter (fun cells -> (made cells).EndsWith "->here")
        let none = cells |> Array.filter (fun cells -> made cells = "")
        let kept = cells |> Array.filter (fun cells -> field cells "kept" = "true")
        printfn "%-20s kept %s  in hand but label missed %d  on the ground %d  no op %d" id (ratio kept cells) (cells.Length - ground.Length - none.Length - kept.Length) ground.Length none.Length
finds "finds, all runs" (fun _ -> true)
finds "finds, 253-b3-head (today's Core and Engine but #257)" (fun cells -> current cells[1])
