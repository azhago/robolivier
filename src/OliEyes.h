#pragma once
// OliEyes SSD1306_i12C.ino (665408c), Oliray, MIT – see OliEyes-LICENSE.txt
namespace oli {
// ---------- Mood definitions ----------
enum Mood {
  NEUTRAL, HAPPY, SAD, ANGRY, SURPRISED, SLEEPY, LOVE, SUSPICIOUS,
  CONFUSED, SCARED, LAUGH, BORED, EXCITED, SHY, ANNOYED, DIZZY, SICK,
  PROUD, FRUSTRATED, CURIOUS,
  MOOD_COUNT
};
// ---------- Eye shape target parameters ----------
struct EyeTarget {
  float w, h, radius;
  float slantInner;
  float slantOuter;
  float squint;
  float yOff;
};

void getMoodTarget(Mood m, bool isRight, EyeTarget &t) {
  switch (m) {
    case HAPPY:
      t = {40, 40, 10, 0, 0, 16, 0};
      break;
    case SAD:
      t = {36, 34, 10, 0, 14, 0, 4};
      break;
    case ANGRY:
      t = {36, 30, 8, 16, 0, 0, 2};
      break;
    case SURPRISED:
      t = {46, 50, 20, 0, 0, 0, -2};
      break;
    case SLEEPY:
      t = {40, 14, 6, 0, 0, 0, 10};
      break;
    case LOVE:
      t = {40, 40, 10, 0, 0, 19, -2};
      break;
    case SUSPICIOUS:
      t = {40, 20, 6, 0, (isRight ? 10.0f : 0.0f), 0, 2};
      break;
    case CONFUSED:
      t = {40, 40, 10, 0, 0, 0, (isRight ? -8.0f : 8.0f)};
      break;
    case SCARED:
      t = {44, 48, 18, 0, 0, 0, -4};
      break;
    case LAUGH:
      t = {42, 42, 10, 0, 0, 26, -2};
      break;
    case BORED:
      t = {40, 16, 8, 0, 6, 0, 8};
      break;
    case EXCITED:
      t = {44, 46, 18, 0, 0, 0, -3};
      break;
    case SHY:
      t = {32, 24, 10, 0, 0, 8, 8};
      break;
    case ANNOYED:
      t = {38, 22, 8, 10, 0, 0, 2};
      break;
    case DIZZY:
      t = {38, 38, 14, 0, 0, 0, 0};
      break;
    case SICK:
      t = {38, (isRight ? 24.0f : 34.0f), 10, 0, 6, 0, 6};
      break;
    case PROUD:
      t = {42, 44, 14, 0, 0, 10, -3};
      break;
    case FRUSTRATED:
      t = {34, 26, 8, 20, 0, 0, 4};
      break;
    case CURIOUS:
      t = {(isRight ? 46.0f : 34.0f), (isRight ? 46.0f : 34.0f), 14, 0, 0, 0, (isRight ? -2.0f : 2.0f)};
      break;
    case NEUTRAL:
    default:
      t = {40, 40, 10, 0, 0, 0, 0};
      break;
  }
}
}
