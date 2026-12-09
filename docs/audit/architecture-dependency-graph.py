import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import FancyBboxPatch, FancyArrowPatch
cols={'impl':'#cfe8cf','adr':'#fff2b3','none':'#f6c9c9'}
N={ # id:(x,y,label,status)
'C1':(0,6,'Contracts\nSecurityEvent, Audit, Health','impl'),
'C2':(0,4.8,'Core\nBoundedEventBuffer, Result','impl'),
'C3':(0,3.6,'Diagnostics\nHealthAggregator','impl'),
'C4':(0,2.4,'Storage\naudit_log + hash chain','impl'),
'C5':(3.6,6,'C5 Service host\n(Windows service)','adr'),
'C6':(3.6,4.8,'C6 Authenticated IPC\n+ command registry','adr'),
'C7':(3.6,3.6,'C7 Signed policy / config\n+ key custody','adr'),
'C8':(3.6,2.4,'C8 Event + alert store\nretention, ACL, facade','none'),
'C9':(3.6,1.2,'C9 Self-protection\nwatchdog, ETW health','adr'),
'C10':(7.4,6,'C10 ETW sensors\nprocess/file/reg/net/WMI','adr'),
'C11':(7.4,4.8,'C11 Event-log + inventory\nsensors, exposure assessor','none'),
'C12':(7.4,3.6,'C12 Ingest pipeline\npriority, seq/gap, enrichment','adr'),
'C13':(7.4,2.4,'C13 Restricted workers\nhash, signature, entropy','adr'),
'C14':(11.2,6,'C14 Detection engine\nrules, windows, baselines','adr'),
'C15':(15,1.2,'C15 Correlation\nmulti-signal, multi-host','none'),
'C16':(11.2,4.8,'C16 Response planner\n+ executor + undo','adr'),
'C17':(11.2,3.6,'C17 WFP isolation\n+ dead-man release','adr'),
'C18':(11.2,2.4,'C18 Evidence capture\n+ export','none'),
'C19':(15,6,'C19 Agent','adr'),
'C20':(15,4.8,'C20 Desktop UI','adr'),
'C21':(15,3.6,'C21 Update / content\nverification','adr'),
'C22':(15,2.4,'C22 Validation lab, replay\nharness, simulators','none'),
}
E=[('C1','C5'),('C3','C5'),('C4','C8'),('C5','C6'),('C8','C12'),
('C5','C10'),('C11','C12'),('C13','C12'),('C12','C14'),('C14','C16'),('C16','C17'),('C16','C18'),('C19','C20'),]
fig,ax=plt.subplots(figsize=(19,8.4))
w,h=3.0,0.85
for k,(x,y,l,s) in N.items():
    ax.add_patch(FancyBboxPatch((x,y),w,h,boxstyle='round,pad=0.02',fc=cols[s],ec='#333',lw=1,zorder=3))
    ax.text(x+w/2,y+h/2,l,ha='center',va='center',fontsize=8.5,zorder=4)
for a,b in E:
    xa,ya,_,_=N[a];xb,yb,_,_=N[b]
    if xa==xb: p=((xa+w/2,ya+(0 if yb<ya else h)),(xb+w/2,yb+(h if yb<ya else 0)))
    elif xa<xb: p=((xa+w,ya+h/2),(xb,yb+h/2))
    else: p=((xa,ya+h/2),(xb+w,yb+h/2))
    ax.add_patch(FancyArrowPatch(p[0],p[1],arrowstyle='-|>',mutation_scale=10,color='#555',lw=0.9,zorder=1,connectionstyle='arc3,rad=0.0'))
ax.plot([10.4,10.65,10.65,10.45],[6.425,6.425,3.9,3.9],color='#555',lw=0.9,zorder=1)
ax.add_patch(FancyArrowPatch((10.6,3.9),(10.4,3.9),arrowstyle='-|>',mutation_scale=10,color='#555',lw=0.9,zorder=1))
heads=[(0,'Foundations (M1/M2 branches)'),(3.6,'Service spine'),(7.4,'Telemetry and pipeline'),(11.2,'Analysis and response'),(15,'Clients, updates, validation, correlation')]
for x,t in heads: ax.text(x+w/2,7.2,t,ha='center',fontsize=10,weight='bold')
ax.text(9.5,0.55,'Arrow A to B: B depends on A. C5 to C18 run in the privileged service except C13 (restricted worker processes), per ADR-0001 and SECURITY_BOUNDARIES; hosting edges are not drawn. C15 depends on C14 and C12 (edge not drawn). Only principal dependencies are drawn; the TIR matrix lists all.',ha='center',fontsize=8)
for i,(s,t) in enumerate([('impl','Implemented (on unmerged M1/M2 branches), tested'),('adr','Design described in an accepted ADR or boundary doc; no code'),('none','No accepted design (at most proposed); no code')]):
    ax.add_patch(plt.Rectangle((0.2+i*6,-0.2),0.4,0.3,fc=cols[s],ec='#333')); ax.text(0.75+i*6,-0.05,t,fontsize=8.5,va='center')
ax.set_xlim(-0.3,18.3);ax.set_ylim(-0.6,7.6);ax.axis('off')
plt.tight_layout();plt.savefig('architecture-dependency-graph.svg');plt.savefig('architecture-dependency-graph.png',dpi=90)
