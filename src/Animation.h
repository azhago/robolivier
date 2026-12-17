#pragma once
#include <stdint.h>
#include <math.h>
#include <string.h>
#include "OliEyes.h"

namespace oli {
// Pixel buffer uses the SSD1306's native vertical pages.
struct Canvas {
    uint8_t bits[1024];
    void dot(int x,int y,bool on=true){
        if(unsigned(x)>=128 || unsigned(y)>=64)return;
        auto &b=bits[x+128*(y>>3)];
        if(on)b|=1<<(y&7);else b&=~(1<<(y&7));
    }
    void disc(int x,int y,int r,bool on=true){
        for(int j=-r;j<=r;j++)for(int i=-r;i<=r;i++)
            if(i*i+j*j<=r*r)dot(x+i,y+j,on);
    }
    static float clamp01(float x){return x<0?0:x>1?1:x;}
    static float smooth(float x){
        x=clamp01(x);return x*x*(3-2*x);
    }
    static float pulse(float t,float center,float width){
        return smooth(1-fabsf(t-center)/width);
    }
    void eye(EyeTarget e,int x,int y,int side,float open){
        int w=int(e.w*.5f),h=1+int((e.h*.5f-1)*open);
        int r=int(e.radius);if(r>h)r=h;if(r>w)r=w;
        for(int i=-w;i<=w;i++){
            int u=abs(i),dx=u-w+r;
            int edge=dx<=0?0:r-int(sqrtf(float(r*r-dx*dx)));
            int cut=int(open*(i*side<0?e.slantInner:e.slantOuter)*u/w);
            int smile=int(open*e.squint*(1-float(i*i)/(w*w)));
            for(int j=-h+(edge>cut?edge:cut);j<=h-(edge>smile?edge:smile);j++)
                dot(x+i,y+j);
        }
    }
    void frame(int id,uint32_t ms){
        memset(bits,0,sizeof bits);
        const Mood moods[]={NEUTRAL,HAPPY,SLEEPY,SURPRISED,NEUTRAL,CURIOUS,LAUGH,
            SUSPICIOUS,SLEEPY,NEUTRAL,ANGRY,SAD,LOVE,DIZZY,CONFUSED,SCARED,
            SCARED,ANNOYED,BORED,SICK,NEUTRAL,NEUTRAL,FRUSTRATED,EXCITED};
        if(unsigned(id)>=24)id=0;
        float t=(ms%6000)*.001f, a=t*1.04719755f;
        float blink=1-pulse(t,2.24f,.14f)-pulse(t,5.48f,.12f);
        for(int s=-1;s<=1;s+=2){
            EyeTarget e;getMoodTarget(moods[id],s>0,e);
            float x=64+28*s,y=32+e.yOff+1.6f*sinf(2*a),op=blink;
            float beat=sinf(6*a);
            switch(id){
            case 0:
                x+=10*(smooth((t-.6f)*5)-smooth((t-1.6f)*5))-8*pulse(t,3.8f,.8f);
                y-=4*pulse(t,3.5f,.6f);break;
            case 1:y-=5*fabsf(sinf(3*a));e.squint+=4*beat;break;
            case 2:{
                e.h=4+2*sinf(2*a);op=1;
                if(s>0)for(int k=0;k<2;k++){
                    int z=int(fmodf(t+k,2)*10),xx=108+z/2,yy=21-z;
                    for(int i=0;i<7;i++){dot(xx+i,yy);dot(xx+6-i,yy+i);dot(xx+i,yy+6);}
                }break;}
            case 3:e.h=37+13*pulse(fmodf(t,2),.4f,.35f);e.w=e.h*.9f;
                y-=4*pulse(fmodf(t,2),.4f,.35f);break;
            case 4:if(s>0)op*=1-pulse(fmodf(t,2),.65f,.38f);else y-=3*pulse(fmodf(t,2),.65f,.38f);break;
            case 5:x+=9*sinf(a);e.h=37+s*8*sinf(a);y-=s*4*sinf(a);break;
            case 6:y+=6*sinf(12*a);e.squint+=6*sinf(12*a);break;
            case 7:e.h+=s*9*cosf(a);x+=9*tanhf(4*sinf(a));break;
            case 8:op=1-smooth(t/5);e.h=39;y+=4*sinf(3*a);op*=1-.6f*pulse(t,1.6f,.5f);break;
            case 9:op=smooth(t/1.3f)*(1-pulse(t,1.5f,.24f)-pulse(t,1.94f,.18f));y+=7*(1-op);break;
            case 10:x+=2*sinf(25*a);e.slantInner+=5*beat;break;
            case 11:y+=3*sinf(a);if(s<0){
                int drop=int(fmodf(t,1.5f)*14);disc(19,46+drop,3);disc(19,43+drop,1);
            }break;
            case 12:{
                int r=9+int(2*beat);disc(int(x)-r,int(y)-6,r+1);disc(int(x)+r,int(y)-6,r+1);
                for(int j=0;j<=2*r;j++)for(int i=j-2*r;i<=2*r-j;i++)dot(int(x)+i,int(y)-3+j);
                continue;}
            case 13:
                for(int i=0;i<180;i++){
                    float b=i*.095f+5*a*s;
                    disc(int(x+i*.115f*cosf(b)),int(y+i*.115f*sinf(b)),1);
                }continue;
            case 14:y-=6;x+=8*tanhf(3*cosf(a));e.h-=6*pulse(t,3,.6f);break;
            case 15:x+=1.8f*sinf(21*a);if(s>0)disc(122,5+int(fmodf(t,1.5f)*24),3);break;
            case 16:x+=9*tanhf(5*sinf(5*a));y+=4*cosf(7*a);break;
            case 17:x+=11*sinf(2*a);y-=13*(1-cosf(2*a))*.5f;break;
            case 18:op=1-pulse(t,3,1);x+=6*sinf(a);break;
            case 19:y+=10*sinf((s+4)*a);x+=5*cosf((4-s)*a);e.h+=8*sinf(4*a);break;
            case 20:op=smooth((t-.6f)/.8f);e.w*=smooth(t/.7f);
                if(t<1.6f)for(int i=0;i<128;i++)dot(i,int(t*40));break;
            case 21:x+=13*sinf(2*a);e.h=28+7*cosf(4*a);break;
            case 22:x+=6*sinf(17*a);break;
            case 23:e.h=45+3*beat;y+=2*beat;break;
            }
            if(e.w>=2)eye(e,int(x),int(y),s,op);
            if(id==23 && op>.85f){
                disc(int(x),int(y),16,false);
                disc(int(x)-6,int(y)-6,5+int(beat),true);
                disc(int(x)+7,int(y)+6,2,true);
            }
        }
        if(id==22)for(int j=0;j<4;j++){
            int row=(ms/80*13+j*19)%64;
            for(int i=0;i<128;i++)dot(i,row,(i+ms/80)%19<8);
        }
    }
};
}
