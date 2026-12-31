using System;
using System.Windows.Media;

namespace Bee {
    // Screen approximation for the full RGB Matrix catalog. All coordinates are
    // normalized key centers. The caller supplies a continuous, speed-adjusted clock.
    internal static class RgbPreview {
        const double Tau = 2 * Math.PI;
        static double Unit(double a) { return a - Math.Floor(a); }
        static double Clamp(double a) { return Math.Max(0, Math.Min(1, a)); }
        static double Hypot(double x, double y) { return Math.Sqrt(x*x + y*y); }
        static double Fold(double a) { return 2 * Math.Abs(Unit(a + .5) - .5); }
        static byte Channel(double h, double s, double v) {
            double ramp = Clamp(Math.Abs(Unit(h) * 6 - 3) - 1);
            return (byte)Math.Round(255 * v * (1 - s + s * ramp));
        }
        static Color Hsv(double h, double s, double v) {
            s=Clamp(s); v=Clamp(v);
            return Color.FromRgb(Channel(h,s,v),Channel(h-1.0/3,s,v),Channel(h+1.0/3,s,v));
        }
        // Repeatable changes without allocating per-key timers or a random generator.
        static double Noise(int i, int frame) {
            unchecked {
                uint n = 0x9e3779b9u * (uint)(i+7) ^ (uint)frame * 0x63d83595u;
                n = (n ^ (n >> 16)) * 0x7feb352du;
                n = (n ^ (n >> 15)) * 0x846ca68bu;
                return (n ^ (n >> 16)) / 4294967296.0;
            }
        }

        internal static Color Pixel(int mode, double x, double y, int index, bool modifier, byte[] rgb, double t, double[][] taps) {
            if(mode<1 || mode>44 || rgb[0]==0) return Colors.Black;
            double h=rgb[3]/256.0, s=rgb[4]/255.0, v=rgb[0]/255.0, span=rgb[2]/255.0;
            double u=.875*x, w=.25*y;
            double dx=u-.4375, dy=w-.125;
            double theta=Math.Atan2(dy,dx)/Tau, radius=Hypot(dx,dy);
            double twin=.21875-Math.Abs(dx), f=Unit(t);
            int row=index/19, col=index%19;
            switch(mode) {
                case 1: break;
                case 2: if(modifier) h+=rgb[2]/256.0; break;
                case 3: h+=span*Math.Floor(4*y)/4; break;
                case 4: h+=span*1.75*x; break;
                case 5: v*=Math.Abs(Math.Sin(Math.PI*t)); break;
                case 6: case 7: case 8: case 9: case 10: case 11: {
                    bool saturation=mode%2==0;
                    double amplitude=saturation?s:v;
                    double band;
                    if(mode<8) band=Clamp(amplitude-8*Math.Abs(.11+.78*x-f));
                    else if(mode<10) band=Unit(amplitude-2*t-3*theta);
                    else band=Unit(amplitude+radius-2*t-theta);
                    if(saturation) s*=band; else v*=band;
                    break;
                }
                case 12: h=f; break;
                case 13: h=u-f; break;
                case 14: h=w-f; break;
                case 15: h+=u+Math.Abs(dy)-f; break;
                case 16: h=1.5*radius+2*t; break;
                case 17: h=3*Hypot(twin,dy)+2*t; break;
                case 18: h=theta+2*t; break;
                case 19: h=radius-theta-2*t; break;
                case 20: case 21: case 22: {
                    double axis=mode==22?twin:dx;
                    h+=(mode-19)*(axis*Math.Cos(Tau*f)+dy*Math.Sin(Tau*f));
                    break;
                }
                case 23: case 24: case 28: case 29: {
                    int frame=(int)Math.Floor(t*(mode==24?2.5:1.25)+Noise(index,12));
                    int key=index;
                    if(mode==29) { key+=(int)Math.Floor(t*7); frame=0; }
                    double pick=Noise(key,frame);
                    if(mode==23) h+=Math.Floor(4*pick)*(rgb[3]<180?45:-45)/256.0;
                    else {
                        h=pick;
                        s=.5+.5*Noise(key+311,frame);
                        if(mode>=28 && Noise(key+607,frame)<.5) v=0;
                    }
                    break;
                }
                case 25: h+=.047*Math.Abs(Math.Sin(Math.PI*t)); break;
                case 26: h+=.047*Fold(u+.5*Math.Sin(Tau*f)); break;
                case 27: h+=.047*Fold(u-f); break;
                case 30: {
                    int step=(int)Math.Floor(7*t)-Math.Abs(9-col);
                    if(Noise(row,step)>.25) v=0;
                    break;
                }
                case 32: {
                    double level=0, clock=t*8+12*Noise(col,71);
                    for(int k=0;k<2;k++) {
                        int cycle=(int)Math.Floor(clock/12)-k;
                        double tail=clock-12*cycle-row-Noise(col,cycle)*5;
                        if(tail>=0) level=Math.Max(level,Clamp(1-tail/5));
                    }
                    h=1.0/3; s=1-.75*Clamp((level-.8)*5); v*=Clamp(level/.8);
                    break;
                }
                default: {
                    // Heat and single-key responses depend on the local history.
                    // Odd spatial modes use only the most recent hit.
                    bool lastOnly=mode>=35 && mode%2==1;
                    int n=taps==null?0:taps.Length;
                    double light=0, hueOffset=0;
                    for(int i=n-1;i>=0;i--) {
                        double[] tap=taps[i];
                        if(tap==null || tap.Length<3 || tap[2]>t) continue;
                        double age=t-tap[2];
                        double ax=(x-tap[0])*.875, ay=(y-tap[1])*.25;
                        double d=Hypot(ax,ay), side=Math.Min(Math.Abs(ax),Math.Abs(ay));
                        bool local=d<.019;
                        double fade=age/.36, glow=0;
                        if(mode==31) glow=Clamp(1-age/2.5)*(local?.4:.12*Clamp(1-d/.15));
                        else if(mode==33 || mode==34) {
                            if(local) {light=Clamp(1-fade);hueOffset=Math.Max(0,.51-fade);break;}
                        } else if(mode<=36) glow=Clamp(1-fade-5*d);
                        else if(mode<=38) glow=Clamp(1-fade-d-16*side);
                        else if(fade>=d) {
                            double behind=fade-d;
                            if(mode<=40) {
                                if(side<.033 && d<.29) {glow=Clamp(1-behind);hueOffset=ay*.25;}
                            } else {
                                glow=Clamp(1-behind);
                                if(mode<=42 && glow>0) hueOffset+=behind;
                            }
                        }
                        light+=glow;
                        if(lastOnly)break;
                    }
                    if(mode==31) {h=(2.0/3)*(1-Clamp((light-1.0/3)*1.5));v*=Clamp(3*light);}
                    else {h+=hueOffset;if(mode!=34)v*=Clamp(light);}
                    break;
                }
            }
            return Hsv(h,s,v);
        }
    }
}
