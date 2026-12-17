#include <Arduino.h>
#include <BluetoothSerial.h>
#include <Adafruit_SSD1306.h>
#include <ESP32Servo.h>
#include "Animation.h"

constexpr int SDA_PIN=21, SCL_PIN=22, HEAD=18, ARMS=19, HEIGHT=64, ADDRESS=0x3C;
BluetoothSerial bt;
Adafruit_SSD1306 oled(128,HEIGHT,&Wire,-1);
Servo head,arms;
bool screen;
int face=0, angle=90, target=90, neutral=1500;
uint32_t stopAt, lastFrame, lastMove;
bool running=false;
oli::Canvas canvas;
uint32_t started=0, idleAfter=0;
int period=0, weights[6]={};
bool autonomous=false;

void expression(int id){
  face=id;
  started=millis();
}

void spontaneous(){
  const int options[]={0,5,1,21,7,18};
  int total=0;
  for(int w:weights)total+=w;
  int pick=random(total);
  for(int i=0;i<6;i++)if((pick-=weights[i])<0){expression(options[i]);break;}
  idleAfter=millis()+period*1000+random(period*400);
}

void stop(){
  if(arms.attached()) arms.writeMicroseconds(neutral);
  running=false;
}

void command(char *line,Stream &port){
  if(!strcmp(line,"STOP")){
    autonomous=false;
    stop();
    target=angle;
    if(head.attached()) head.detach();
    if(arms.attached()) arms.detach();
    return;
  }
  if(!strcmp(line,"HELLO")){
    port.println("ROBOLIVIER2");
    return;
  }
  int delaySec,w[6];
  int only;
  if(sscanf(line,"EYE %d",&only)==1 && only>=0 && only<24){
    autonomous=false;
    expression(only);
    return;
  }
  if(sscanf(line,"AUTO %d %d %d %d %d %d %d",&delaySec,&w[0],&w[1],&w[2],&w[3],&w[4],&w[5])==7){
    if(delaySec<2 || delaySec>120)return;
    int total=0;
    for(int n:w){if(n<0 || n>100)return;total+=n;}
    if(!total)return;
    memcpy(weights,w,sizeof w);
    period=delaySec;
    autonomous=true;
    stop();
    spontaneous();
    return;
  }
  int f,h,v,t,n;
  char extra;
  if(sscanf(line,"RUN %d %d %d %d %d %c",&f,&h,&v,&t,&n,&extra)!=5 ||
     f<0 || f>23 || h<0 || h>180 || v< -100 || v>100 ||
     t<0 || t>2000 || n<1400 || n>1600) return;
  autonomous=false;
  expression(f);
  target=h;
  if(!head.attached()){
    head.attach(HEAD,1000,2000);
    head.write(angle);
  }
  neutral=n;
  if(!arms.attached()) arms.attach(ARMS,1000,2000);
  stop();
  if(v && t){
    stopAt=millis()+t;
    running=true;
    arms.writeMicroseconds(n+v*4);
  }
}

struct Reader{
  char line[64];
  unsigned used=0;
  void poll(Stream &port){
    for(int i=0;i<64 && port.available();i++){
      int c=port.read();
      if(c=='\n'){
        if(used<sizeof line){line[used]=0; command(line,port);}
        used=0;
      }else if(c!='\r' && used<sizeof line) line[used++]=c;
    }
  }
} usb,radio;

void draw(uint32_t now){
  uint32_t elapsed=now-started;
  if(face==8 && elapsed>=6000)expression(2);
  if((face==9 || face==20) && elapsed>=6000)expression(0);
  canvas.frame(face,now-started<0x80000000u?now-started:0);
  memcpy(oled.getBuffer(),canvas.bits,sizeof canvas.bits);
  oled.display();
}
void setup(){
  Serial.begin(115200);
  Wire.begin(SDA_PIN,SCL_PIN);
  screen=oled.begin(SSD1306_SWITCHCAPVCC,ADDRESS,true,false);
  bt.begin("Robolivier");
}
void loop(){
  usb.poll(Serial);
  radio.poll(bt);
  uint32_t now=millis();
  if(running && int32_t(now-stopAt)>=0) stop();
  if(now-lastMove>=18 && angle!=target){
    lastMove=now;
    angle+=target>angle?1:-1;
    head.write(angle);
  }
  if(autonomous && int32_t(now-idleAfter)>=0) spontaneous();
  if(screen && now-lastFrame>=40){
    lastFrame=now;
    draw(now);
  }
  delay(1);
}

