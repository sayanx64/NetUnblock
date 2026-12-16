# Builds src/ui/index.html (the app window) from the layouts (template.html), the scene engine (scene.js),
# the app bridge (app.js / app.css) and the five photos. Run after editing anything in ui-src.
import base64,os
D=os.path.dirname(os.path.abspath(__file__))
rd=lambda n:open(os.path.join(D,n),encoding='utf-8').read()
html,js,app,css=rd('template.html'),rd('scene.js'),rd('app.js'),rd('app.css')
for n in ('ember','dusk','night','redmoon','peaks'):
    b=base64.b64encode(open(os.path.join(D,'img',n+'.jpg'),'rb').read()).decode()
    js=js.replace('__%s__'%n.upper(),'data:image/jpeg;base64,'+b)
a=html.index('const fx={poster');end='requestAnimationFrame(frame);'
b=html.index(end,html.index('function frame(t)'))+len(end)
html=html[:a]+js+'\n'+app+html[b:]
html=html.replace('</style>',css+'</style>',1)
import re
html=re.sub(r'<title>.*?</title>','<title>NetUnblock</title>',html,1);html=re.sub(r'(?<!Z-)(?<!from )NetUnblock','Z-NetUnblock',html)
out=os.path.join(D,'..','src','ui','index.html');os.makedirs(os.path.dirname(out),exist_ok=True)
open(out,'w',encoding='utf-8').write(html);print(out,len(html))
