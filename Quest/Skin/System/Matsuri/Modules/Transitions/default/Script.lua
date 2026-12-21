local ui = require("harbor")
FADE_OUT_SECONDS, FADE_IN_SECONDS = .15, .18
function onStart() ui.load() end
function fadeOut(t) ui.curtain(t) end
function loading() ui.curtain(1) end
function fadeIn(t) ui.curtain(1-t) end
