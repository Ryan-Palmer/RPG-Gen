// #444: what the first (lost) and the second line of each pair were after, by two readers. node again-tally.cjs <folder>
const fs = require("fs"), path = require("path")
const folder = process.argv[2]
const key = JSON.parse(fs.readFileSync(path.join(folder, "key.json"), "utf8"))
const read = name => Object.fromEntries([...fs.readFileSync(path.join(folder, name), "utf8").matchAll(/^\W*(\d+)\W+hides=(\w+)\s+first=(\w+)\s+second=(\w+)/gm)].map(found => [found[1], found.slice(2)]))
const [a, b] = [read("a.txt"), read("b.txt")]
const count = test => key.filter(one => test(a[one.Case], b[one.Case])).length
console.log(key.length, "pairs; read", Object.keys(a).length, Object.keys(b).length)
for (const [index, name] of ["hides", "first", "second"].entries())
    console.log(name, "A", count(x => x[index] === "yes"), "B", count((x, y) => y[index] === "yes"), "both", count((x, y) => x[index] === "yes" && y[index] === "yes"), "agree", count((x, y) => x[index] === y[index]))
const hides = (x, y) => x[0] === "yes" && y[0] === "yes"
for (const [name, get] of [["A", x => x], ["B", (x, y) => y]]) {
    const table = (first, second) => count((x, y) => hides(x, y) && get(x, y)[1] === first && get(x, y)[2] === second)
    console.log(name, "somebody hides (both): lost for the secret, then the secret", table("yes", "yes"), "| secret, then other", table("yes", "no"), "| other, then secret", table("no", "yes"), "| other, other", table("no", "no"))
}
