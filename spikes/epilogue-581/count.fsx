#load "books.fsx"
open RPGGen.Core
open Books
printfn "%d books" all.Length
for index, book in List.indexed all do
    let due = Epilogue.due (closed book.Ready)
    let people = due |> Option.map _.People |> Option.defaultValue []
    printfn "%2d %-34s %-18s %2d pages  %d people: %s" index book.Run book.Scenario book.Ready.Length people.Length
        (people |> List.map (fun told -> sprintf "%A:%s" told.Part (told.Fact.Replace(told.Who.Name, "X") |> fun fact -> fact[..45])) |> String.concat " | ")
