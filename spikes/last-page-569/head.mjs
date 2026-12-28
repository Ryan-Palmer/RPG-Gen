// Writes today's arm: play.fsx and refs.fsx with every DLL taken from another build's folder. node spikes/last-page-569/head.mjs <build folder>
import fs from 'fs';
const build = process.argv[2].replace(/\\/g, '/');
const refs = fs.readFileSync('spikes/refs.fsx', 'utf8').replace(/#r "[^"]*\/([^"\/]+\.dll)"/g, `#r "${build}/$1"`);
const play = fs.readFileSync('spikes/last-page-569/play.fsx', 'utf8')
  .replace('#load "../refs.fsx"', '#load "refs.fsx"')
  .replace(/#r "[^"]*\/([^"\/]+\.dll)"/g, `#r "${build}/$1"`);
if (refs.includes('"../src/') || play.includes('"../../src/')) throw new Error('a reference to this build is left');
fs.mkdirSync('.run/head-play', { recursive: true });
fs.writeFileSync('.run/head-play/refs.fsx', refs);
fs.writeFileSync('.run/head-play/play.fsx', play);
