/// The rolling chronicle (#29) on the server. After a page is stored (and after its picture, so the chronicler never
/// runs beside FLUX.3), the chronicler re-tells the story so far when an entry is due (TablePrompts.chronicleDue: every
/// `TablePrompts.chronicleEvery` pages; code writes it when the answer cannot be kept, #269); the entry is recorded in chronicle.jsonl and sent as ChronicleReady. It runs while
/// the turn still holds the story's pen and the next turn waits for it (Pictures.settled), so a slice never depends on
/// a race. A chronicle that cannot be written never costs the page: the reason goes to the log, and the entry is due
/// again after the next page.
module RPGGen.Server.Chronicles

open System
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

/// Write and record the chronicle entry after the last of the pages, if one is due: the line recorded, or None.
type Chronicler = StoryHeader -> Page list -> Task<Store.ChronicleLine option>

/// How long one entry may take (one short call to the model), the server's own deadline.
let deadline = TimeSpan.FromMinutes 2.0

/// A chronicler asking `write` (Backend.Chronicle) and recording in `root`; `log` hears why an entry is missing.
let recorder
    (write: string -> CancellationToken -> Task<Result<Schema.ChronicleReply, string>>)
    (root: Store.StoriesRoot)
    (log: Log.Note -> unit)
    : Chronicler =
    fun header pages ->
        task {
            let number = pages |> List.tryLast |> Option.map _.Number |> Option.defaultValue 0
            let missing (reason: string) = log (Log.because $"story {header.Id}, page {number}: no chronicle" reason)

            try
                use limit = new CancellationTokenSource(deadline)
                let! entry = (TableCalls.chronicleEntry write header.Title pages limit.Token).WaitAsync limit.Token

                match entry with
                | None -> return None
                | Some(Error error) ->
                    missing error
                    return None
                | Some(Ok(chronicle, refused)) ->
                    refused
                    |> Option.iter (fun reason ->
                        log (Log.because $"story {header.Id}, page {number}: the chronicle was written by code" reason))

                    match Store.appendChronicle root header.Id number chronicle with
                    | Ok() ->
                        return
                            Some(
                                { Number = number
                                  Chronicle = chronicle }
                                : Store.ChronicleLine
                            )
                    | Error error ->
                        missing error
                        return None
            with error ->
                missing error.Message
                return None
        }
