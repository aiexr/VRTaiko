local sky
function activate()
    sky = TEXTURE:CreateTextureSync("../1_Title/Background.png")
end
function draw()
    sky:Draw(0, 0)
end
