#include <Arduino.h>
#include <esp_gap_bt_api.h>
#include <BluetoothSerial.h>
#include <Adafruit_SH110X.h>
#include <ESP32Servo.h>
#include "Animation.h"

constexpr int SDA_PIN=21, SCL_PIN=22, HEAD=25, ARMS=26, HEIGHT=64, ADDRESS=0x3C;
constexpr int HEAD_LEFT_US=1100, HEAD_CENTER_US=1500, HEAD_RIGHT_US=1900;
BluetoothSerial bt;
Adafruit_SH1106G oled(128,HEIGHT,&Wire,-1);
Servo head,arms;

int headPulse(int position){
  // The desktop control defaults to a travel range of 60 to 120.
  return HEAD_CENTER_US + (constrain(position,60,120)-90)*(HEAD_RIGHT_US-HEAD_LEFT_US)/60;
}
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
    head.attach(HEAD,HEAD_LEFT_US,HEAD_RIGHT_US);
    head.writeMicroseconds(headPulse(angle));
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

void drawBluetooth(){
  oled.clearDisplay();
  for(int dx=-1;dx<=1;dx++){
    oled.drawLine(64+dx,8,64+dx,56,SH110X_WHITE);
    oled.drawLine(64+dx,8,78+dx,21,SH110X_WHITE);
    oled.drawLine(78+dx,21,50+dx,43,SH110X_WHITE);
    oled.drawLine(50+dx,21,78+dx,43,SH110X_WHITE);
    oled.drawLine(78+dx,43,64+dx,56,SH110X_WHITE);
  }
  oled.display();
}

void draw(uint32_t now){
  static bool connected=false;
  static bool showingLogo=false;
  static uint32_t connectedAt=0;
  bool client=bt.hasClient();
  if(client!=connected){
    connected=client;
    showingLogo=client;
    connectedAt=now;
    if(client)drawBluetooth();
  }
  if(showingLogo && now-connectedAt<1500)return;
  showingLogo=false;
  uint32_t elapsed=now-started;
  if(face==8 && elapsed>=6000)expression(2);
  if((face==9 || face==20) && elapsed>=6000)expression(0);
  canvas.frame(face,now-started<0x80000000u?now-started:0);
  // Mark the whole display dirty before copying the frame directly.
  oled.clearDisplay();
  memcpy(oled.getBuffer(),canvas.bits,sizeof canvas.bits);
  oled.display();
}
void setup(){
  Serial.begin(115200);
  Wire.begin(SDA_PIN,SCL_PIN);
  screen=oled.begin(ADDRESS);
  bt.onAuthComplete([](bool success){
    Serial.println(success?"BT AUTH OK":"BT AUTH FAILED");
  });
  if(!bt.begin("Robolivier")){
    Serial.println("BT INIT FAILED");
    return;
  }
  esp_bt_pin_code_t pin={'1','2','3','4'};
  esp_err_t result=esp_bt_gap_set_pin(ESP_BT_PIN_TYPE_FIXED,4,pin);
  Serial.printf("BT PIN CONFIG %s\n",esp_err_to_name(result));
}
void loop(){
  usb.poll(Serial);
  radio.poll(bt);
  uint32_t now=millis();
  if(running && int32_t(now-stopAt)>=0) stop();
  if(now-lastMove>=18 && angle!=target){
    lastMove=now;
    angle+=target>angle?1:-1;
    head.writeMicroseconds(headPulse(angle));
  }
  if(autonomous && int32_t(now-idleAfter)>=0) spontaneous();
  if(now-lastFrame>=40){
    lastFrame=now;

    if(screen)draw(now);
  }
  delay(1);
}

