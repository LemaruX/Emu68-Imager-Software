#include <stdio.h>
#include <stdlib.h>
#include <proto/exec.h>
#include <proto/graphics.h>
#include <proto/intuition.h>
#include <graphics/gfxbase.h>
#include <graphics/displayinfo.h>
struct GfxBase *GfxBase; struct IntuitionBase *IntuitionBase;
int main(int argc,char**argv){
  int i,d;
  GfxBase=(struct GfxBase*)OpenLibrary("graphics.library",39);
  IntuitionBase=(struct IntuitionBase*)OpenLibrary("intuition.library",39);
  printf("ChipRevBits0=0x%02x (bit0 ECS Agnus? 0x%02x)\n",(unsigned)GfxBase->ChipRevBits0,(unsigned)GfxBase->ChipRevBits0);
  for(i=1;i<argc;i++){
    ULONG id=strtoul(argv[i],0,16); struct DimensionInfo dim; int max=0;
    DisplayInfoHandle h=FindDisplayInfo(id);
    if(h && GetDisplayInfoData(h,(UBYTE*)&dim,sizeof dim,DTAG_DIMS,0)) max=dim.MaxDepth;
    printf("%08lx reported MaxDepth=%d, opens at depth:",id,max);
    for(d=1;d<=8;d++){
      ULONG err=0; struct Screen*s=OpenScreenTags(0,SA_DisplayID,id,SA_Depth,d,SA_Behind,TRUE,SA_Quiet,TRUE,SA_ShowTitle,FALSE,SA_ErrorCode,&err,TAG_END);
      if(s){ printf(" %d",d); CloseScreen(s);} else printf(" (%d:err%lu)",d,err);
    }
    printf("\n");
  }
  return 0;
}
