// Level 1, Kuru Vaha: Akbaba Mührü ve mühürlü taş kapı.
// Mühür yuvarlak bir bronz madalyon, ortasında akbaba başı; ikiye kırılmış (sol yarı: Akbaba Kayası'ndaki yuva,
// sağ yarı: Kuru Dere'deki Çakal Reis). Kapı mesanın girişini kapatan oyma taş levha, ortasında boş mühür yuvası.
// Çıktılar Assets/Sprites/Environment/Props/ altına kopyalanır (32 PPU, alt orta pivot).
pal({
  k: "#140c08",                                            // dış hat
  a: "#3b2410", b: "#6e4419", c: "#a8732c", d: "#d9a648", e: "#f6dc8a", // bronz
  s: "#3e2c20", t: "#5e4431", u: "#82644a", v: "#a7875f", w: "#c8ab80", x: "#e0c9a0", // kumtaşı
  h: "#0d0705", H: "#22150e",                              // yuvanın karanlığı
  n: "#2e1c10", o: "#55361d", p: "#7d5630", q: "#a77c48",  // dal
  z: "#e9e1cc", Z: "#b9ad93",                              // kemik
  g: "#ffe9a0",                                            // ışık
})
ramps("abcde", "stuvwx", "nopq", "hH")

// ---------- Mühür: 24x24 madalyon ----------
sprite("_akbaba", `
..aaa....
.aaaaa...
.aaeaaaa.
.aaaaaaaa
..aaa..aa
..aaa...a
.aaaa....
aaaaaa...
aaaaaaa..
.a.a.a...`)

sprite("_muhur", { w: 24, h: 24 },
  circ(12, 12, 11, "b"),
  circ(12, 12, 10, "d"),
  clip([4, 24, 24, 4, 24, 24], circ(12, 12, 10, "c")),
  circ(12, 12, 7, "b"),
  circ(12, 12, 6, "c"),
  clip([0, 0, 24, 0, 0, 24], ring(12, 12, 6, "d")),
  (c) => {
    for (let i = 0; i < 8; i++) {               // kenardaki perçinler
      const t = (i / 8) * Math.PI * 2 + 0.4
      const x = Math.round(12 + Math.cos(t) * 8.5), y = Math.round(12 + Math.sin(t) * 8.5)
      c.px(x, y, x + y < 24 ? "e" : "b")
    }
    for (const [x, y] of [[5, 7], [6, 5], [7, 4], [9, 3]]) c.px(x, y, "e")   // kenarın parıltısı
  },
  stamp("_akbaba", 8, 7),
)
const crack = [[12, 0], [11, 4], [13, 8], [11, 12], [13, 16], [11, 20], [12, 24]]
const leftPoly = [0, 0, ...crack.flat().slice(0), 0, 24]
const rightPoly = [24, 0, ...crack.flat(), 24, 24]
sprite("muhur_tam", { w: 24, h: 24, outline: "k" }, stamp("_muhur", 0, 0))
sprite("muhur_sol", { w: 24, h: 24, outline: "k", crop: true }, clip(leftPoly, stamp("_muhur", 0, 0)))
sprite("muhur_sag", { w: 24, h: 24, outline: "k", crop: true }, clip(rightPoly, stamp("_muhur", 0, 0)))

// ---------- Taş kapı: 80x144, mesanın girişini kapatır ----------
function gate(c, filled) {
  c.rect(0, 0, 80, 144, "u")
  // taş sıraları: kaymalı derzler
  for (let y = 0, row = 0; y < 144; y += 16, row++) {
    c.hline(0, y, 80, "t")
    const off = row % 2 ? 0 : 13
    for (let x = off; x < 80; x += 26) c.vline(x, y, 16, "t")
  }
  c.rect(0, 0, 80, 2, "w"); c.rect(0, 0, 2, 144, "v"); c.rect(78, 0, 2, 144, "s")
  // oyma çerçeve
  c.box(6, 6, 68, 132, "s"); c.box(7, 7, 66, 130, "w")
  c.rect(8, 8, 64, 128, "v")
  // akbaba kabartması: açık kanatlar, yuva kanatların ortasında
  const wingL = [40, 30, 10, 22, 6, 34, 14, 40, 8, 48, 20, 50, 16, 58, 30, 56, 40, 64]
  const wingR = [40, 30, 70, 22, 74, 34, 66, 40, 72, 48, 60, 50, 64, 58, 50, 56, 40, 64]
  const off = (a, d) => a.map((v, i) => v + d)
  c.poly(off(wingL, 1), "t"); c.poly(off(wingR, 1), "t")      // kabartmanın gölgesi
  c.poly(wingL, "w"); c.poly(wingR, "w")
  for (const [x0, y0, x1, y1] of [[12, 30, 34, 40], [12, 44, 34, 48], [20, 53, 36, 54], [68, 30, 46, 40], [68, 44, 46, 48], [60, 53, 44, 54]])
    c.line(x0, y0, x1, y1, "u")
  c.ellipse(40, 31, 9, 4, "x")                                 // boyun tüyü yakası
  for (let x = 32; x <= 48; x += 3) c.px(x, 34, "v")
  c.rect(38, 23, 4, 7, "w")                                   // çıplak boyun
  c.ellipse(41, 20, 5, 4, "w"); c.px(43, 19, "s")              // baş ve göz
  c.poly([45, 18, 51, 19, 51, 24, 49, 22, 46, 22], "v")       // kanca gaga
  c.vline(36, 18, 12, "t")
  c.rect(34, 100, 12, 30, "w"); c.poly([34, 130, 40, 136, 46, 130], "w")                // kuyruk
  for (let y = 104; y < 128; y += 4) c.hline(36, y, 8, "u")
  // mühür yuvası
  c.circ(40, 80, 15, "s")
  c.circ(40, 80, 13, filled ? "a" : "h")
  if (!filled) { c.ring(40, 80, 13, "H"); c.hline(30, 72, 3, "H") }
  // yazıtlar
  for (const y of [108, 114, 120]) { c.hline(14, y, 14, "t"); c.hline(52, y, 14, "t") }
  // aşınma: sıraların altında yağmur izi
  for (const x of [5, 23, 57, 75]) c.vline(x, 2, 6, "t")
  c.dither(8, 126, 64, 10, "v", "u", 0.5)                      // dipte toz ve sıçrama kiri
}
sprite("akbaba_kapi", { w: 80, h: 144, outline: "k" }, (c) => gate(c, false))
sprite("akbaba_kapi_dolu", { w: 80, h: 144, outline: "k" },
  (c) => gate(c, true), stamp("muhur_tam", 26, 66), glow("eg", { r: 5, strength: 0.4, where: [40, 80, 16] }))

// ---------- Akbaba yuvası: 64x20, Akbaba Kayası'nın tepesinde ----------
sprite("_dal", "pq\nop")
sprite("akbaba_yuva", { w: 64, h: 20, outline: "k" },
  ellipse(32, 14, 30, 6, "o"),
  ellipse(32, 11, 24, 3, "n"),
  (c) => {
    const lines = [[2, 14, 28, 8], [10, 18, 44, 12], [20, 9, 62, 15], [4, 11, 30, 19], [36, 18, 60, 10], [14, 16, 50, 17], [24, 10, 56, 8], [8, 12, 40, 15]]
    for (const [x0, y0, x1, y1] of lines) c.line(x0, y0, x1, y1, "p")
    c.line(0, 10, 8, 12, "q"); c.line(56, 9, 63, 6, "q"); c.line(44, 6, 52, 10, "q")
  },
  // kemikler: kaburga ve küçük kafatası
  line(14, 9, 22, 4, "z"), line(17, 9, 25, 5, "Z"), line(46, 8, 51, 3, "z"),
  ellipse(40, 8, 3, 2, "z"), px(39, 8, "n"), px(41, 8, "n"),
)

sheet("akbaba_muhur_hepsi", ["muhur_*", "akbaba_*"], { pad: 2 })
