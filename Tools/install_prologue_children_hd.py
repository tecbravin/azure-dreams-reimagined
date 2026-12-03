"""Install HD prologue children without changing native clips, source or Classic resources."""
import install_remaining_residents_hd as pack
pack.N=pack.P/'Assets/AzureDreams/Resources/Town/Residents/Prologue'
pack.O=pack.P/'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Prologue'
CONFIG=[('YoungNico','YoungNico',3,'exec-c5ae4081-1093-45d0-9b83-8bd17984f0e3.png',4),('YoungKoh','YoungKoh',2,'exec-d7ab9f2c-3dc7-4f3f-9f8f-028fd2240bb3.png',4)]
if __name__=='__main__':
 pack.O.mkdir(parents=True,exist_ok=True)
 for c in CONFIG:pack.install(*c,width_scale=1.035)
