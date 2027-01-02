/// Which stories are in the hands of work that does not hold their pen (Scribe): an opening, a portrait at a counter, a
/// picture of a thing. A story is not deleted while one of them has it, and none takes it while it is deleted.
module RPGGen.Server.Holds

open System

/// The holders of each story, or -1 while it is deleted. A shared sink, changed only under its lock (the CLAUDE.md
/// exception).
let private held = ref Map.empty<string, int>

let private count (id: string) = held.Value |> Map.tryFind id |> Option.defaultValue 0

let private set (id: string) (holders: int) =
    held.Value <- if holders = 0 then held.Value.Remove id else held.Value.Add(id, holders)

/// Keep the story from being deleted until disposed; None while it is being deleted. Read the story after this.
let hold (id: string) : IDisposable option =
    lock held (fun () ->
        if count id < 0 then
            None
        else
            set id (count id + 1)

            Some
                { new IDisposable with
                    member _.Dispose() = lock held (fun () -> set id (count id - 1)) })

/// Run `work` (the delete) with nobody holding the story; None if somebody does.
let alone (id: string) (work: unit -> 'result) : 'result option =
    let isFree =
        lock held (fun () ->
            let isFree = count id = 0

            if isFree then
                set id -1

            isFree)

    if not isFree then
        None
    else
        try
            Some(work ())
        finally
            lock held (fun () -> set id 0)
