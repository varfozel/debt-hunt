"""Where things lie. OUT: everything the scripts make, not in git. PROJECT: the Unity project in which this folder lies."""
import os
HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/")
OUT = os.environ.get("PROPS_OUT", HERE + "/out").replace("\\", "/")
PROJECT = os.environ.get("PROPS_PROJECT", os.path.dirname(os.path.dirname(HERE))).replace("\\", "/")
