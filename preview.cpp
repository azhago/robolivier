#include <stdlib.h>
#include <stdio.h>
#include "src/Animation.h"
int main(){
    oli::Canvas c;
    FILE *f=fopen("pc/eyes.bin","wb");
    if(!f)return 1;
    for(int id=0;id<24;id++){
        int changes=0;
        oli::Canvas prev={};
        for(int ms=0;ms<6000;ms+=40){
            c.frame(id,ms);
            if(memcmp(c.bits,prev.bits,1024))changes++;
            prev=c;
            if(fwrite(c.bits,1,1024,f)!=1024)return 2;
        }
        printf("%d: %d changes\n",id,changes);
        if(changes<20)return 3;
    }
    return fclose(f);
}
