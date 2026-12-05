# Menu fonts

Source for every family: github.com/google/fonts, licence OFL-1.1 (each folder holds its OFL.txt). CSS role is `boxer.css` `:root` (`--title`, `--display`, `--body`, `--mono`); weights are those index.html:8 loads.

- Cormorant Garamond (`--title`, ofl/cormorantgaramond): `CormorantGaramond[wght].ttf`, `CormorantGaramond-Italic[wght].ttf` (variable); CSS weights 500, 600, 700 upright, 500 italic.
- IBM Plex Sans Condensed (`--display`, ofl/ibmplexsanscondensed): `IBMPlexSansCondensed-Medium.ttf`, `-SemiBold.ttf`, `-Bold.ttf` (static); CSS weights 500, 600, 700.
- IBM Plex Sans (`--body`, ofl/ibmplexsans): `IBMPlexSans[wdth,wght].ttf` (variable); CSS weights 400, 600 (upright only).
- IBM Plex Mono (`--mono`, ofl/ibmplexmono): `IBMPlexMono-Medium.ttf` (static); CSS weight 500 (the only one loaded; other weights fall to it in the source).
- Noto Serif SC (`--cjk-serif`, Chinese fallback of the title, ofl/notoserifsc): `NotoSerifSC[wght].ttf` (variable); CSS weight 700.

Oswald (700) is also in index.html:8 but is used only by the opening and the Last Gate canvas, not the menu; not included.
