/// Retrieval's memories on the server (#31, docs/design/retrieval.md). After a page is stored (and after its picture,
/// its reading and its chronicle entry, so a new entry is embedded with its page), the page's memories are embedded
/// (Recall.remember) and their vectors added to the story's memory.jsonl. It runs while the turn still holds the
/// story's pen and the next turn waits for it (Pictures.settled). Nothing is sent to the page. A step that fails
/// never costs the page: the reason goes to the log, and the next turn embeds what is missing or recalls nothing.
module RPGGen.Server.Memories

open System
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

/// Embed the memories of the pages (the last one's are new) and keep their vectors.
type Rememberer = StoryHeader -> Page list -> Task<unit>

/// How long one step may take (one short request a page that has no vectors yet), the server's own deadline.
let deadline = TimeSpan.FromSeconds 30.0

/// A rememberer over `recaller` (its embedder and its shelf); `log` hears what went wrong.
let recorder (recaller: Recall.Recaller) (log: string -> unit) : Rememberer =
    fun header pages ->
        task {
            let number = pages |> List.tryLast |> Option.map _.Number |> Option.defaultValue 0
            let trouble (what: string) = log $"story {header.Id}, page {number}: not remembered ({what})"

            try
                use limit = new CancellationTokenSource(deadline)

                match! (Recall.remember recaller header.Id pages limit.Token).WaitAsync limit.Token with
                | Ok _ -> ()
                | Error error -> trouble error
            with error ->
                trouble error.Message
        }
