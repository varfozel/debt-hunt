using System;

namespace DebtHunt.World
{
    // Which forest a new campaign grows. Until the first win only those where the way to work is short: whoever plays for the first time
    // shall not spend his days walking. Later any forest there is. A code that somebody types is always his own affair.
    public static partial class CampaignRules
    {
        // Meters by road from the cabin to the big site of rank 2 and of rank 3, at most.
        // At 555 m six pieces came home from rank 3 within one day with 33 s to spare, at 660 m they would not.
        internal const float FirstWay2=450,FirstWay3=600;
        internal const int LowWood=100000,HighWood=1000000;

        // Measured with the game's own roads by the self-test "forests", see tests/near.txt. Another generator needs another list.
        internal static readonly int[] FirstWoods=
        {
            8651,100000,105400,109000,113800,118000,122200,127000,133000,139000,151000,154000,158200,162400,166000,169000,
            173200,178600,182200,185800,189400,193000,197200,204400,208000,212200,217000,221200,225400,229600,232000,236200,
            239800,247000,250600,256000,260200,263200,267400,272800,275800,278800,283000,289600,295000,298600,302200,306400,
            311200,317200,320800,325600,329800,334000,338200,343600,347200,350800,355600,358600,365800,368800,101800,376600,
            381400,385600,388000,395200,399400,406000,409600,415000,419200,422800,428800,433600,439000,442600,447400,450400,
            454600,458800,463600,468400,472600,478600,482800,486400,490000,494800,499600,503800,507400,515200,520600,523000,
            528400,535600,540400,544600,548200,551800,556000,560200,563200,568000,573400,577600,582400,587200,592000,596200,
            600400,606400,612400,616600,623200,626800,632200,635800,638200,641800,649000,652600,658000,663400,667000,670000,
            676000,686200,689200,692200,698800,702400,706600,712000,718000,722800,727600,730600,733000,736600,739600,743200,
            752200,757000,759400,763000,770800,775600,778600,785200,788200,792400,796600,800200,803200,807400,813400,817000,
            821800,826000,828400,832600,837400,841000,845800,850600,854200,858400,862600,869800,874000,877600,881200,886000,
            891400,896200,902200,908200,913600,916600,922600,926800,929800,937000,942400,946000,949600,953200,956200,959800,
            964600,968200,973000,977200,980800,985600,991600,996400
        };

        // roll(a,b): a number from a up to b-1. used: there is a saved game of it, played or not.
        internal static int Wood(int wins,int last,Func<int,int,int> roll,Predicate<int> used)
        {
            if(wins>0)
                while(true)
                {
                    int any=roll(LowWood,HighWood);
                    if(any!=last && !used(any)) return any;
                }
            int n=FirstWoods.Length,from=roll(0,n);
            for(int i=0;i<n;i++)
            {
                int near=FirstWoods[(from+i)%n];
                if(near!=last && !used(near)) return near;
            }
            // Every one of them has been played and none was won. Then one of the others, near ones are not left.
            return Wood(1,last,roll,used);
        }
    }
}
