#include <Arduino.h>
#include <Wire.h>
#include <Adafruit_GFX.h>
#include <Adafruit_SSD1306.h>
#include <ArduinoJson.h>
#include <utility>

TwoWire secondBus(1);
Adafruit_SSD1306 clockOled(128,64,&Wire,-1);
Adafruit_SSD1306 hardwareOled(128,64,&secondBus,-1);
JsonDocument metrics;
char packet[512];
size_t length=0;
bool dropping=false, connected=false, clockOk=false, hardwareOk=false;
unsigned long lastPacket=0, bootStarted=0;
bool booting=true, updating=false, updateShown=false;
constexpr unsigned long BOOT_MS=2000, TIMEOUT_MS=5000;
// 56 x 32, MSB first; derived from docs/assets/logo.png.
const uint8_t PROGMEM bootLogo[] = {
  0x00, 0x1f, 0xff, 0xff, 0xff, 0xf0, 0x00,
  0x00, 0x7f, 0xff, 0xff, 0xff, 0xfc, 0x00,
  0x00, 0xf0, 0x00, 0x00, 0x00, 0x1e, 0x00,
  0x00, 0xc0, 0x00, 0x00, 0x00, 0x06, 0x00,
  0x01, 0xc0, 0x00, 0x00, 0x7c, 0x07, 0x00,
  0x01, 0x80, 0x00, 0x00, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0x00, 0x00, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0x00, 0x00, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0x00, 0x00, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0x00, 0xfe, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0x00, 0xfe, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0x7c, 0xfe, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0xfe, 0xfe, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0xfe, 0xfe, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0xfe, 0xfe, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0xfe, 0xfe, 0xfe, 0x03, 0x00,
  0x01, 0x80, 0x7c, 0x7c, 0x7e, 0x03, 0x00,
  0x01, 0x80, 0x00, 0x00, 0x00, 0x03, 0x00,
  0x01, 0x80, 0x00, 0xc0, 0x00, 0x03, 0x00,
  0x01, 0x80, 0x01, 0xc1, 0x00, 0x03, 0x00,
  0x01, 0x80, 0x03, 0x63, 0x00, 0x03, 0x00,
  0x01, 0x83, 0xff, 0x27, 0xff, 0x83, 0x00,
  0x01, 0x87, 0xfe, 0x34, 0xff, 0xc3, 0x00,
  0x01, 0x80, 0x00, 0x1c, 0x00, 0x03, 0x00,
  0x01, 0x80, 0x00, 0x18, 0x00, 0x03, 0x00,
  0x01, 0xc0, 0x00, 0x00, 0x00, 0x07, 0x00,
  0x00, 0xe0, 0x00, 0x00, 0x00, 0x0e, 0x00,
  0x00, 0x7f, 0xff, 0xff, 0xff, 0xfc, 0x00,
  0x00, 0x3f, 0xff, 0xff, 0xff, 0xf8, 0x00,
  0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
  0x00, 0x07, 0xe0, 0x00, 0x0f, 0xc0, 0x00,
  0x00, 0x07, 0xe0, 0x00, 0x0f, 0xc0, 0x00
};

String number(const char* key, int decimals=0) {
  return metrics[key].isNull() ? String("--") : String(metrics[key].as<float>(),decimals);
}
void text(Adafruit_SSD1306 &d,int x,int y,const String &s,int size=1) {
  d.setTextSize(size); d.setCursor(x,y); d.print(s);
}
void prepare(Adafruit_SSD1306 &d) {
  d.clearDisplay(); d.setTextColor(SSD1306_WHITE); d.setTextWrap(false);
}
void waiting(Adafruit_SSD1306 &d) {
  prepare(d); text(d,35,18,"OmniStats"); text(d,25,35,"Aguardando PC"); d.display();
}
void splash(Adafruit_SSD1306 &d) {
  prepare(d);
  d.drawBitmap(36,16,bootLogo,56,32,SSD1306_WHITE);
  d.display();
}
void updateScreen(Adafruit_SSD1306 &d) {
  prepare(d);
  d.drawBitmap(36,16,bootLogo,56,32,SSD1306_WHITE);
  text(d,22,55,"Atualizando...");
  d.display();
}
void showWaiting() {
  if(clockOk) waiting(clockOled);
  if(hardwareOk) waiting(hardwareOled);
}
void showUpdate() {
  if(clockOk) updateScreen(clockOled);
  if(hardwareOk) updateScreen(hardwareOled);
}
const char* condition(int code) {
  if(code==0) return "Limpo";
  if(code==1 || code==2) return "Parc. nub.";
  if(code==3) return "Nublado";
  if(code==45 || code==48) return "Nevoa";
  if(code>=95) return "Tempestade";
  if((code>=71 && code<=77) || code==85 || code==86) return "Neve";
  if(code>=51 && code<=82) return "Chuva";
  return "--";
}
void renderClock() {
  if(!clockOk) return;
  prepare(clockOled);
  String date=String(metrics["weekday"] | "")+" "+String(metrics["date"] | "--/--");
  text(clockOled,(128-date.length()*6)/2,0,date);
  text(clockOled,19,16,metrics["time"] | "--:--",3);
  clockOled.drawFastHLine(0,41,128,SSD1306_WHITE);
  if(metrics["weatherTemp"].isNull()) text(clockOled,0,47,"Clima indisponivel");
  else {
    text(clockOled,0,44,number("weatherTemp")+"C",2);
    String description=condition(metrics["weatherCode"] | -1);
    text(clockOled,128-description.length()*6,43,description);
    String range="M:"+number("weatherMax")+" m:"+number("weatherMin");
    text(clockOled,128-range.length()*6,55,range);
  }
  clockOled.display();
}
void bar(int y,float value) {
  hardwareOled.drawRect(0,y,128,7,SSD1306_WHITE);
  if(value>=0) hardwareOled.fillRect(2,y+2,(int)(constrain(value,0.0f,100.0f)*124/100),3,SSD1306_WHITE);
}
void renderHardware() {
  if(!hardwareOk) return;
  prepare(hardwareOled);
  text(hardwareOled,0,0,"GPU: "+number("gpu")+"%");
  text(hardwareOled,94,0,number("gpuTemp")+"C");
  bar(10,metrics["gpu"] | -1.0f);
  text(hardwareOled,0,22,"CPU: "+number("cpu")+"%");
  bar(32,metrics["cpu"] | -1.0f);
  text(hardwareOled,0,44,"RAM: "+number("ramUsed",1)+"/"+number("ramTotal",1)+"G");
  float used=metrics["ramUsed"] | -1.0f, total=metrics["ramTotal"] | -1.0f;
  bar(55,(used>=0 && total>0)?used/total*100:-1);
  hardwareOled.display();
}
bool initOled(TwoWire &bus, Adafruit_SSD1306 &d) {
  for (uint8_t addr : {0x3C,0x3D}) {
    bus.beginTransmission(addr);
    if (bus.endTransmission()==0) return d.begin(SSD1306_SWITCHCAPVCC,addr,false,false);
  }
  return false;
}
void setup() {
  Serial.begin(115200);
  Wire.begin(21,22,100000); secondBus.begin(18,19,100000);
  clockOk=initOled(Wire,clockOled); hardwareOk=initOled(secondBus,hardwareOled);
  if(clockOk) splash(clockOled);
  if(hardwareOk) splash(hardwareOled);
  bootStarted=millis();
}
void loop() {
  while(Serial.available()) {
    char c=Serial.read();
    if(c=='\n') {
      if(!dropping && length) {
        packet[length]='\0'; JsonDocument incoming;
        if(!deserializeJson(incoming,packet) && incoming["version"].as<int>()==1) {
          const char* status=incoming["status"] | "";
          bool isUpdate=strcmp(status,"updating")==0;
          if(isUpdate || (incoming["time"].is<const char*>() && incoming["date"].is<const char*>())) {
            lastPacket=millis(); connected=true;
            updating=isUpdate;
            if(!isUpdate) metrics=std::move(incoming);
            if(!booting) {
              if(updating) {
                if(!updateShown) showUpdate();
                updateShown=true;
              } else {
                updateShown=false; renderClock(); renderHardware();
              }
            }
          }
        }
      }
      length=0; dropping=false;
    } else if(c!='\r' && !dropping) {
      if(length<sizeof(packet)-1) packet[length++]=c; else dropping=true;
    }
  }
  if(connected && millis()-lastPacket>TIMEOUT_MS) {
    connected=false; updating=false; updateShown=false;
    if(!booting) showWaiting();
  }
  if(booting && millis()-bootStarted>=BOOT_MS) {
    booting=false;
    if(!connected) showWaiting();
    else if(updating) { showUpdate(); updateShown=true; }
    else { renderClock(); renderHardware(); }
  }
  delay(10);
}
