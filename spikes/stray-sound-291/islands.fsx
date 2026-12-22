// Sound and silence runs of saved WAVs (10 ms windows, engine's SILENCE_LEVEL), #291: each sound after a silence of
// at least <pause> seconds, up to the next silence of 0.3 s.  dotnet fsi islands.fsx <pause> <wav> ...
open System
open System.IO

let samples (path: string) =
    let bytes = File.ReadAllBytes path
    let rec chunk at =
        let id = Text.Encoding.ASCII.GetString(bytes, at, 4)
        let size = BitConverter.ToInt32(bytes, at + 4)
        if id = "data" then at + 8, min size (bytes.Length - at - 8) else chunk (at + 8 + size + size % 2)
    let rate = BitConverter.ToInt32(bytes, 24)
    let channels = int (BitConverter.ToInt16(bytes, 22))
    let format = BitConverter.ToInt16(bytes, 20)
    let bits = int (BitConverter.ToInt16(bytes, 34))
    let start, size = chunk 12
    let step = bits / 8 * channels
    rate, Array.init (size / step) (fun index ->
        let at = start + index * step
        if bits = 16 then float (BitConverter.ToInt16(bytes, at)) / 32767.0
        elif format = 3s then float (BitConverter.ToSingle(bytes, at))
        else failwith $"{path}: {bits} bits format {format}")

let args = fsi.CommandLineArgs |> Array.tail
let gap = float args[0]

for path in args[1..] do
    let rate, sound = samples path
    let loud = sound |> Array.chunkBySize (rate / 100) |> Array.map (Array.exists (fun value -> abs value > 0.01))
    // runs of equal windows: (loud, start window, length)
    let runs =
        (loud |> Array.indexed |> Array.fold (fun runs (index, isLoud) ->
            match runs with
            | (was, start, length) :: rest when was = isLoud -> (was, start, length + 1) :: rest
            | _ -> (isLoud, index, 1) :: runs) [])
        |> List.rev
    let rec found before rest =
        match rest with
        | (false, _, length) :: tail when float length / 100.0 >= gap && not (List.isEmpty before) ->
            // the sound after it, up to the next silence of at least 0.3 s
            let island = tail |> List.takeWhile (fun (isLoud, _, run) -> isLoud || run < 30)
            let island = island |> List.rev |> List.skipWhile (fun (isLoud, _, _) -> not isLoud) |> List.rev
            if not island.IsEmpty then
                let (_, start, _) = island.Head
                let (_, last, lastLength) = List.last island
                let after = tail |> List.skip island.Length |> List.tryHead |> Option.map (fun (_, _, run) -> float run / 100.0) |> Option.defaultValue 0.0
                let loudest = sound[start * rate / 100 .. min (sound.Length - 1) ((last + lastLength) * rate / 100)] |> Array.map abs |> Array.max
                printfn "%s\tgap %.2f\tat %.2f\tsound %.2f\tpeak %.2f\tthen %.2f" (Path.GetFileName path) (float length / 100.0) (float start / 100.0) (float (last + lastLength - start) / 100.0) loudest after
            found (List.head rest :: before) tail
        | head :: tail -> found (head :: before) tail
        | [] -> ()
    found [] runs
